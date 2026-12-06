using Application.Features.CommunityDashboard.Common;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Responses;

namespace Application.Features.CommunityDashboard.MatchAnswers;

public class MatchAnswersQueryHandler(DashboardAuthorization authorization, DashboardGameplay gameplay, IQuestionDataService questions)
    : IRequestHandler<MatchAnswersQuery, ProgressionPage<MatchAnswerDto>>
{
    public async Task<ProgressionPage<MatchAnswerDto>> Handle(MatchAnswersQuery request, CancellationToken ct)
    {
        DashboardPaging.Validate(request.Page, request.PageSize);
        if (request.MatchId <= 0 || request.PlayerId <= 0) throw DashboardAuthorization.Invalid();
        var scope = await authorization.ResolveAsync(request.UserId, false, ct);
        if (!await gameplay.Query(scope).AnyAsync(x => x.MatchId == request.MatchId && x.PlayerProfileId == request.PlayerId, ct))
            throw DashboardAuthorization.NotFound();
        // Internal trusted read only AFTER checking this specific participant and match against current staff scope.
        var history = await questions.HistoryAsync(null, request.PlayerId, request.MatchId, request.Page, request.PageSize, ct);
        var bank = await questions.GetQuestionsByIdAsync(history.Items.Select(x => x.QuestionId).Distinct().ToArray(), ct);
        return new() { Page = history.Page, PageSize = history.PageSize, Total = history.Total,
            Items = history.Items.Select(x => new MatchAnswerDto { Response = x, Question = bank.FirstOrDefault(q => q.QuestionId == x.QuestionId) }).ToList() };
    }
}
