using Domain.Models.QuestionData;

using Microsoft.EntityFrameworkCore;

using Shared.Requests.QuestionData;
namespace Infrastructure.Services;

public sealed partial class CatalogPublicationService
{
    private async Task<bool> ChildConflict(QuestionDataRequest q, CancellationToken ct)
    {
        var choices = q.Choices.Select(x => x.ChoiceId).ToList(); var items = q.Items.Select(x => x.ItemId).ToList(); var pairs = q.Pairs.Select(x => x.PairId).ToList(); var options = q.Options.Select(x => x.OptionId).ToList();
        return await db.Set<MCQChoice>().AnyAsync(x => choices.Contains(x.ChoiceId) && x.QuestionId != q.QuestionId, ct)
         || await db.Set<OrderingItem>().AnyAsync(x => items.Contains(x.ItemId) && x.QuestionId != q.QuestionId, ct)
         || await db.Set<MatchingPair>().AnyAsync(x => pairs.Contains(x.PairId) && x.QuestionId != q.QuestionId, ct)
         || await db.Set<DragDropOption>().AnyAsync(x => options.Contains(x.OptionId) && x.QuestionId != q.QuestionId, ct);
    }
}
