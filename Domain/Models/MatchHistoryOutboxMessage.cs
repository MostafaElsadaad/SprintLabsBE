namespace Domain.Models;

public class MatchHistoryOutboxMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public long MatchId { get; set; }
    public long PlayerProfileId { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime NextAttemptAtUtc { get; set; }
    public int Attempts { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public string? LeaseId { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public string? LastFailureType { get; set; }
    public string? AnalyticsResultJson { get; set; }
    public DateTime? AnalyticsReceivedAtUtc { get; set; }
}
