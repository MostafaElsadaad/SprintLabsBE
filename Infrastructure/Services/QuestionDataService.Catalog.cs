using System.Text.Json;

using Domain.Models.Catalog;
using Domain.Models.QuestionData;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using Shared.Requests.QuestionData;

namespace Infrastructure.Services;

public partial class QuestionDataService
{
    private IQueryable<Question> EligibleQuestions(bool publishedOnly = false)
    {
        var managed = context.Set<CatalogQuestion>();
        var enforce = publishedOnly || configuration?.GetValue<bool>("CatalogPublication:EnforcePublishedQuestions") == true;
        return Questions().Where(q => !context.Set<CatalogRetirement>().Any(r => r.QuestionId == q.QuestionId) && (managed.Any(c => c.QuestionId == q.QuestionId && c.Active) || (!enforce && !managed.Any(c => c.QuestionId == q.QuestionId))));
    }
    private async Task<List<QuestionDataRequest>> MapCatalogAsync(List<Question> rows, CancellationToken ct)
    {
        var ids = rows.Select(q => q.QuestionId).ToList();
        var sources = await context.Set<CatalogQuestion>().AsNoTracking().Where(q => ids.Contains(q.QuestionId)).ToDictionaryAsync(q => q.QuestionId, q => q.SourceJson, ct);
        return rows.Select(q => sources.TryGetValue(q.QuestionId, out var raw) ? JsonSerializer.Deserialize<QuestionDataRequest>(raw, CatalogValidation.Json)! : QuestionDataMapping.Question(q)).ToList();
    }
    public async Task EnsureLibraryQuestionsEligibleAsync(IReadOnlyCollection<Guid> questionIds, CancellationToken ct)
    {
        if (questionIds.Count == 0) return;
        var ids = questionIds.Distinct().ToList(); var existing = await Questions().Where(q => ids.Contains(q.QuestionId)).Select(q => q.QuestionId).ToListAsync(ct);
        var eligible = await EligibleQuestions().Where(q => ids.Contains(q.QuestionId)).Select(q => q.QuestionId).ToListAsync(ct);
        if (existing.Except(eligible).Any()) throw Error("A selected library question is not currently published for play.");
    }
    private string? CatalogImageUrl(Guid imageId)
    {
        if (!context.Set<CatalogAsset>().AsNoTracking().Any(a => a.ImageId == imageId)) return null;
        var configured = configuration?["CatalogPublication:PublicAssetBaseUrl"] ?? ""; var origin = CatalogValidation.Origin(configured.TrimEnd('/') + "/");
        return new Uri(origin, imageId + ".png").AbsoluteUri;
    }
}
