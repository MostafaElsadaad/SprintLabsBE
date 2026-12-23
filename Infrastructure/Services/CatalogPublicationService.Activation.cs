using System.Net;
using System.Text.Json;

using Domain.Models.Catalog;

using Microsoft.EntityFrameworkCore;

using Shared.Catalog;

using static Infrastructure.Services.CatalogValidation;

namespace Infrastructure.Services;

public sealed partial class CatalogPublicationService
{
    public async Task<CatalogReceipt> ActivateAsync(Guid id, CancellationToken ct)
    {
        var release = await Find(id, ct); if (release.Status == "active") return await Receipt(release, ct);
        if (release.Status != "staged") throw Conflict("Only a fully staged release can be activated.");
        var manifest = Parse(release.ManifestJson);
        if (Array(manifest, "assets").Count > 0) Origin(Settings.PublicAssetBaseUrl);
        CatalogReceipt remote;
        try
        {
            if (Settings.DataApiKey.Length < 32) throw new HttpRequestException();
            var origin = Origin(Settings.DataBaseUrl); Require(origin.AbsolutePath == "/", "DataBaseUrl must be an origin without a path.");
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(origin, "/internal/catalog/releases/" + id)); request.Headers.Add("X-Catalog-Key", Settings.DataApiKey);
            using var response = await data.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException();
            if (response.Content.Headers.ContentLength is > 1024 * 1024) throw new HttpRequestException();
            await using var stream = await response.Content.ReadAsStreamAsync(ct); using var buffer = new MemoryStream(); var block = new byte[8192]; int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0) { if (buffer.Length + read > 1024 * 1024) throw new HttpRequestException(); buffer.Write(block, 0, read); }
            remote = JsonSerializer.Deserialize<CatalogReceipt>(buffer.ToArray(), Json) ?? throw new JsonException();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException) { throw QuestionDataService.Error("Data catalog readiness is unavailable.", HttpStatusCode.ServiceUnavailable); }
        var local = await Receipt(release, ct);
        if (remote.Status != "ready" || remote.PublicationId != id || remote.Environment != release.Environment || remote.ContextId != release.ContextId || remote.ManifestSha256 != release.ManifestSha256 || remote.Questions == null || remote.Questions.Count != local.Questions.Count || remote.Questions.Any(x => x == null) || remote.Questions.Select(x => x.QuestionId).Distinct().Count() != remote.Questions.Count || !remote.Questions.OrderBy(x => x.QuestionId).SequenceEqual(local.Questions.OrderBy(x => x.QuestionId))) throw Conflict("Data catalog receipt does not match this exact release.");
        // Re-read after HTTP. Context generation update is an EF concurrency compare-and-swap.
        db.ChangeTracker.Clear();
        return await Transaction(async () =>
        {
            release = await Find(id, ct); if (release.Status == "active") return await Receipt(release, ct);
            var context = await db.Set<CatalogContext>().SingleOrDefaultAsync(x => x.ContextId == release.ContextId, ct);
            var expected = Number(manifest, "expectedGeneration"); if ((context?.Generation ?? 0) != expected) throw Conflict("Catalog context generation is stale; create a fresh publication preview.");
            if (context == null) { context = new CatalogContext { ContextId = release.ContextId }; db.Add(context); }
            foreach (var item in Array(manifest, "questions"))
            {
                var qid = Id(item, "questionId"); var current = await db.Set<CatalogQuestion>().SingleAsync(x => x.QuestionId == qid, ct); if (current.ContextId != release.ContextId || current.SourceSha256 != Text(item, "sourceSha256")) throw Conflict();
                current.Active = true;
                var restored = await db.Set<CatalogRetirement>().SingleOrDefaultAsync(x => x.QuestionId == qid, ct);
                if (restored != null) db.Remove(restored);
                if (item.TryGetProperty("replacesQuestionId", out var old) && old.ValueKind != JsonValueKind.Null)
                {
                    var previousId = Id(item, "replacesQuestionId"); var previous = await db.Set<CatalogQuestion>().SingleOrDefaultAsync(x => x.QuestionId == previousId, ct);
                    if (previous != null) { if (previous.ContextId != release.ContextId) throw Conflict("Revision predecessor belongs to another context."); previous.Active = false; }
                    var nativePrevious = await db.Set<Domain.Models.QuestionData.Question>().SingleOrDefaultAsync(x => x.QuestionId == previousId, ct);
                    if (nativePrevious != null)
                    {
                        var nativeCurrent = await db.Set<Domain.Models.QuestionData.Question>().SingleAsync(x => x.QuestionId == qid, ct);
                        if (nativePrevious.Curriculum != nativeCurrent.Curriculum || nativePrevious.Grade != nativeCurrent.Grade || nativePrevious.Language != nativeCurrent.Language || nativePrevious.Subject != nativeCurrent.Subject || nativePrevious.Term != nativeCurrent.Term) throw Conflict("Revision predecessor belongs to another context.");
                        if (!await db.Set<CatalogRetirement>().AnyAsync(x => x.QuestionId == previousId, ct)) db.Add(new CatalogRetirement { QuestionId = previousId, ContextId = release.ContextId, PublicationId = id, RetiredAtUtc = DateTime.UtcNow });
                    }
                }
            }
            context.Generation++; release.Generation = context.Generation; release.Status = "active"; release.DataReceiptJson = JsonSerializer.Serialize(remote, Json); await db.SaveChangesAsync(ct); return await Receipt(release, ct);
        }, ct);
    }
}
