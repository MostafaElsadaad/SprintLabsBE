using Application.Features.CommunityDashboard.Common;
using MediatR;
using Shared.Responses;

namespace Application.Features.CommunityDashboard.MatchReports;

public class MatchReportsQueryHandler(DashboardAuthorization authorization, DashboardGameplay gameplay)
    : IRequestHandler<MatchReportsQuery, ProgressionPage<MatchReportDto>>
{
    public async Task<ProgressionPage<MatchReportDto>> Handle(MatchReportsQuery request, CancellationToken ct)
    {
        DashboardPaging.Validate(request.Page, request.PageSize);
        var scope = await authorization.ResolveAsync(request.UserId, false, ct);
        var (from, to) = DashboardPeriod.Range(request.From, request.To);
        var rows = await gameplay.ReadAsync(scope, from, to, ct, request.ClassId);
        var groups = rows.GroupBy(x => x.MatchId).OrderByDescending(g => g.First().Match.CompletedAt ?? g.First().Match.EndedAt)
            .ThenByDescending(g => g.Key).ToList();
        return new() { Page = request.Page, PageSize = request.PageSize, Total = groups.Count,
            Items = groups.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).Select(g => new MatchReportDto
            {
                MatchId = g.Key, MatchCode = g.First().Match.MatchCode, StartedAt = g.First().Match.StartedAt,
                CompletedAt = g.First().Match.CompletedAt ?? g.First().Match.EndedAt, ParticipantsCount = g.Count(),
                CorrectAnswers = g.Sum(x => (long)x.CorrectAnswers), WrongAnswers = g.Sum(x => (long)x.WrongAnswers),
                Accuracy = DashboardGameplay.Accuracy(g), ParticipationHours = DashboardGameplay.Hours(g)
            }).ToList() };
    }
}
