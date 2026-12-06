namespace Application.Features.CommunityDashboard.MatchReports;

public class MatchReportDto
{
    public long MatchId { get; set; }
    public string MatchCode { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int ParticipantsCount { get; set; }
    public long CorrectAnswers { get; set; }
    public long WrongAnswers { get; set; }
    public decimal Accuracy { get; set; }
    public decimal ParticipationHours { get; set; }
}
