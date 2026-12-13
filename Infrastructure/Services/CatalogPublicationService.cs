using System.Data;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Domain.Models.Catalog;
using Domain.Services;

using Infrastructure.DataAccess;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Shared.Catalog;
using Shared.Options;

using static Infrastructure.Services.CatalogValidation;

namespace Infrastructure.Services;

public sealed partial class CatalogPublicationService(ApplicationDbContext db, IOptions<CatalogPublicationOptions> options, HttpClient data) : ICatalogPublicationService
{
    private CatalogPublicationOptions Settings => options.Value;
    public void Authenticate(string? key)
    {
        if (!Settings.Enabled || Settings.ApiKey.Length < 32 || string.IsNullOrWhiteSpace(Settings.EnvironmentName)) throw QuestionDataService.Error("Catalog publication is disabled.", HttpStatusCode.ServiceUnavailable);
        if (key == null || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(key)), SHA256.HashData(Encoding.UTF8.GetBytes(Settings.ApiKey)))) throw QuestionDataService.Error("Catalog service authentication required.", HttpStatusCode.Unauthorized);
    }
    private async Task<CatalogRelease> Find(Guid id, CancellationToken ct)
    {
        var release = await db.Set<CatalogRelease>().SingleOrDefaultAsync(x => x.PublicationId == id, ct) ?? throw QuestionDataService.Error("Catalog release not found.", HttpStatusCode.NotFound);
        Require(release.Environment == Settings.EnvironmentName, "Wrong catalog environment."); return release;
    }
    private static Exception Conflict(string reason = "Catalog immutable content conflicts with existing records.") => QuestionDataService.Error(reason, HttpStatusCode.Conflict);
    private async Task<T> Transaction<T>(Func<Task<T>> action, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try { var result = await action(); await tx.CommitAsync(ct); return result; }
        catch (DbUpdateException) { await tx.RollbackAsync(CancellationToken.None); db.ChangeTracker.Clear(); throw Conflict("Catalog state changed concurrently or identifiers conflict; retry the same release."); }
        catch { await tx.RollbackAsync(CancellationToken.None); db.ChangeTracker.Clear(); throw; }
    }
    public Task<CatalogReceipt> CreateAsync(CatalogReleaseRequest request, CancellationToken ct)
    {
        var m = Manifest(request.ManifestJson, request.ManifestSha256, Settings.EnvironmentName); var id = Id(m, "publicationId");
        return Transaction(async () =>
        {
            var existing = await db.Set<CatalogRelease>().SingleOrDefaultAsync(x => x.PublicationId == id, ct);
            if (existing != null) { if (existing.ManifestJson != request.ManifestJson || existing.ManifestSha256 != request.ManifestSha256) throw Conflict(); return await Receipt(existing, ct); }
            var release = new CatalogRelease { PublicationId = id, ContextId = Id(m, "contextId"), Environment = Settings.EnvironmentName, ManifestJson = request.ManifestJson, ManifestSha256 = request.ManifestSha256 };
            db.Add(release); await db.SaveChangesAsync(ct); return await Receipt(release, ct);
        }, ct);
    }
    public async Task<CatalogReceipt> GetAsync(Guid id, CancellationToken ct) => await Receipt(await Find(id, ct), ct);
    private async Task<CatalogReceipt> Receipt(CatalogRelease release, CancellationToken ct)
    {
        var m = Parse(release.ManifestJson); var chunks = await db.Set<CatalogChunk>().AsNoTracking().Where(x => x.PublicationId == release.PublicationId).Select(x => x.ChunkJson).ToListAsync(ct);
        return new()
        {
            PublicationId = release.PublicationId,
            ContextId = release.ContextId,
            Environment = release.Environment,
            ManifestSha256 = release.ManifestSha256,
            Status = release.Status,
            Generation = release.Generation,
            Questions = Array(m, "questions").Select(q => new CatalogQuestionReceipt(Id(q, "questionId"), Text(q, "sourceSha256"))).ToList(),
            ReceivedQuestions = chunks.SelectMany(c => Array(Parse(c), "questions")).Select(q => Id(q, "questionId")).Distinct().Count(),
            ReceivedAssets = chunks.SelectMany(c => Array(Parse(c), "assets")).Select(q => Id(q, "imageId")).Distinct().Count()
        };
    }
    public async Task<CatalogContextReceipt> ContextAsync(Guid id, CancellationToken ct)
    {
        Require(id != Guid.Empty); var context = await db.Set<CatalogContext>().AsNoTracking().SingleOrDefaultAsync(x => x.ContextId == id, ct);
        return new(id, Settings.EnvironmentName, context?.Generation ?? 0, await db.Set<CatalogQuestion>().Where(x => x.ContextId == id && x.Active).OrderBy(x => x.QuestionId).Select(x => x.QuestionId).ToListAsync(ct));
    }
    public Task<byte[]?> AssetAsync(Guid id, CancellationToken ct) => db.Set<CatalogAsset>().AsNoTracking().Where(x => x.ImageId == id).Select(x => x.PngBytes).SingleOrDefaultAsync(ct);
    public async Task<CatalogInventoryResponse> InventoryAsync(CatalogInventoryRequest request, CancellationToken ct)
    {
        Require(request.Environment == Settings.EnvironmentName && request.Questions != null && request.Questions.Count <= 25 && request.Questions.All(x => x != null && x.SourceJson != null)); Require(request.Questions.Sum(x => Encoding.UTF8.GetByteCount(x.SourceJson)) <= 8 * 1024 * 1024);
        Require(request.Questions.Select(x => x.QuestionId).Distinct().Count() == request.Questions.Count);
        var items = new List<CatalogInventoryItem>();
        foreach (var item in request.Questions)
        {
            Digest(item.SourceJson, item.SourceSha256); var q = Source(item.SourceJson, item.QuestionId);
            if (await ChildConflict(q, ct)) { items.Add(new(item.QuestionId, "conflict", "A stable answer identifier belongs to another question.")); continue; }
            var existing = await db.Set<CatalogQuestion>().AsNoTracking().SingleOrDefaultAsync(x => x.QuestionId == item.QuestionId, ct);
            if (existing != null) { items.Add(new(item.QuestionId, existing.SourceSha256 == item.SourceSha256 && existing.SourceJson == item.SourceJson ? "identical" : "conflict", existing.SourceSha256 == item.SourceSha256 && existing.SourceJson == item.SourceJson ? null : "Source content differs.")); continue; }
            var native = await QuestionDataService.Questions(db).AsNoTracking().SingleOrDefaultAsync(x => x.QuestionId == item.QuestionId, ct);
            items.Add(new(item.QuestionId, native == null ? "missing" : QuestionDataService.SameContent(native, QuestionDataValidation.Question(q)) ? "adoptable" : "conflict", native != null && !QuestionDataService.SameContent(native, QuestionDataValidation.Question(q)) ? "Native question content differs." : null));
        }
        return new(items);
    }
}
