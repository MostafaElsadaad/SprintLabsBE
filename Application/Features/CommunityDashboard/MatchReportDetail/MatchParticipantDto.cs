namespace Application.Features.CommunityDashboard.MatchReportDetail;

public class MatchParticipantDto
{
    public long PlayerId { get; set; }
    public string Name { get; set; } = "";
    public int Position { get; set; }
    public int CorrectAnswers { get; set; }
    public int WrongAnswers { get; set; }
    public bool IsWinner { get; set; }
}
