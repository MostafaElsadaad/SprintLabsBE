using Infrastructure.Services;
using Microsoft.Extensions.Options;
using Shared.Options;

namespace API.BackgroundServices;

public sealed class MatchHistoryOutboxWorker(IServiceScopeFactory scopes,
    IOptions<MatchHistoryBrokerOptions> options, ILogger<MatchHistoryOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            var dispatched = false;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                dispatched = await scope.ServiceProvider.GetRequiredService<MatchHistoryOutboxDispatcher>()
                    .DispatchOneAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                logger.LogWarning("Match history dispatch is unavailable. FailureType: {FailureType}",
                    error.GetType().Name);
            }
            if (!dispatched)
            {
                try { await Task.Delay(TimeSpan.FromSeconds(options.Value.PollIntervalSeconds), stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            }
        }
    }
}
