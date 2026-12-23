using Domain.Models;
using Domain.Services;
using Infrastructure.DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Options;

namespace Infrastructure.Services;

public sealed class MatchHistoryOutboxDispatcher(ApplicationDbContext context,
    IMatchHistoryEventPublisher publisher, IOptions<MatchHistoryBrokerOptions> options,
    TimeProvider clock, ILogger<MatchHistoryOutboxDispatcher> logger)
{
    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var id = await Ready(now).OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Select(x => x.Id).FirstOrDefaultAsync(ct);
        if (id == null) return false;

        var lease = Guid.NewGuid().ToString();
        var leaseUntil = now.AddSeconds(options.Value.LeaseSeconds);
        // The conditional UPDATE is the cross-process claim. A read alone is not a lock.
        var claimed = await Ready(now).Where(x => x.Id == id).ExecuteUpdateAsync(set => set
            .SetProperty(x => x.LeaseId, lease).SetProperty(x => x.LeaseUntilUtc, leaseUntil)
            .SetProperty(x => x.Attempts, x => x.Attempts + 1), ct);
        if (claimed == 0) return false;

        var message = await context.MatchHistoryOutboxMessages.AsNoTracking()
            .SingleAsync(x => x.Id == id && x.LeaseId == lease, ct);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.PublishTimeoutSeconds));
            await publisher.PublishAsync(message.Id, message.PayloadJson, timeout.Token);
            var published = clock.GetUtcNow().UtcDateTime;
            await Owned(id, lease).ExecuteUpdateAsync(set => set
                .SetProperty(x => x.PublishedAtUtc, published)
                .SetProperty(x => x.LeaseId, (string?)null)
                .SetProperty(x => x.LeaseUntilUtc, (DateTime?)null)
                .SetProperty(x => x.LastFailureType, (string?)null), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // On shutdown/crash the lease expires. A confirmed-but-unrecorded send may
            // redeliver with the same event ID; the data inbox handles that duplicate.
            throw;
        }
        catch (Exception error)
        {
            var delay = Math.Min(300, Math.Pow(2, Math.Min(message.Attempts, 9)));
            var next = clock.GetUtcNow().UtcDateTime.AddSeconds(delay);
            var failureType = error.GetType().Name;
            await Owned(id, lease).ExecuteUpdateAsync(set => set
                .SetProperty(x => x.NextAttemptAtUtc, next)
                .SetProperty(x => x.LastFailureType, failureType)
                .SetProperty(x => x.LeaseId, (string?)null)
                .SetProperty(x => x.LeaseUntilUtc, (DateTime?)null), ct);
            // Exceptions can embed connection URIs and credentials. Log only the type.
            logger.LogWarning("Match history event {EventId} will retry. FailureType: {FailureType}", id, failureType);
        }
        return true;
    }

    private IQueryable<MatchHistoryOutboxMessage> Ready(DateTime now) =>
        context.MatchHistoryOutboxMessages.Where(x => x.PublishedAtUtc == null &&
            x.NextAttemptAtUtc <= now && (x.LeaseUntilUtc == null || x.LeaseUntilUtc <= now));

    private IQueryable<MatchHistoryOutboxMessage> Owned(string id, string lease) =>
        context.MatchHistoryOutboxMessages.Where(x => x.Id == id && x.LeaseId == lease && x.PublishedAtUtc == null);
}
