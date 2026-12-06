using Shared.Requests.QuestionData;
using Shared.Responses;

namespace Application.Features.CommunityDashboard.MatchAnswers;

public class MatchAnswerDto
{
    public QuestionDataRequest? Question { get; set; }
    public QuestionHistoryResponse Response { get; set; } = new();
}
