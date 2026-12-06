using MediatR;

namespace Application.Features.CommunityDashboard.MatchReportDetail;

public class MatchReportDetailQuery : IRequest<List<MatchParticipantDto>>
{
    public long UserId { get; set; }
    public long MatchId { get; set; }
}
