using MediatR;
using Shared.Responses;

namespace Application.Features.CommunityDashboard.MatchAnswers;

public class MatchAnswersQuery : IRequest<ProgressionPage<MatchAnswerDto>>
{
    public long UserId { get; set; }
    public long MatchId { get; set; }
    public long PlayerId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
