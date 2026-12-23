namespace Shared.Options;

public class MatchHistoryBrokerOptions
{
    public const string SectionName = "MatchHistoryBroker";
    public const string EventType = "student.question-history.recorded.v1";
    public bool Enabled { get; set; }
    public bool ReceiveAnalytics { get; set; }
    public string ConnectionUri { get; set; } = string.Empty;
    public string EnvironmentName { get; set; } = string.Empty;
    public string Exchange { get; set; } = "sprintlabs.events";
    public string RoutingKey { get; set; } = EventType;
    public int PollIntervalSeconds { get; set; } = 5;
    public int PublishTimeoutSeconds { get; set; } = 15;
    public int LeaseSeconds { get; set; } = 120;
}
