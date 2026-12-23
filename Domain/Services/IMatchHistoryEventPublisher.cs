namespace Domain.Services;

public interface IMatchHistoryEventPublisher
{
    // Success means the broker confirmed routing; failure must leave the outbox retryable.
    Task PublishAsync(string eventId, string payloadJson, CancellationToken ct);
}
