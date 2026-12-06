using Application.Features.CommunityDashboard.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.CommunityDashboard.MatchReportDetail;

public class MatchReportDetailQueryHandler(DashboardAuthorization authorization, DashboardGameplay gameplay)
    : IRequestHandler<MatchReportDetailQuery, List<MatchParticipantDto>>
{
    public async Task<List<MatchParticipantDto>> Handle(MatchReportDetailQuery request, CancellationToken ct)
    {
        if (request.MatchId <= 0) throw DashboardAuthorization.Invalid();
        var scope = await authorization.ResolveAsync(request.UserId, false, ct);
        var rows = await gameplay.Query(scope).Where(x => x.MatchId == request.MatchId)
            .OrderBy(x => x.Position).ThenBy(x => x.PlayerProfileId)
            .Select(x => new MatchParticipantDto { PlayerId = x.PlayerProfileId, Name = x.PlayerProfile.Name,
                Position = x.Position, CorrectAnswers = x.CorrectAnswers, WrongAnswers = x.WrongAnswers, IsWinner = x.IsWinner }).ToListAsync(ct);
        if (rows.Count == 0) throw DashboardAuthorization.NotFound();
        return rows;
    }
}
