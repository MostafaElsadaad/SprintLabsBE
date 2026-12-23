using System.Globalization;
using System.Text.Json;
using Infrastructure.DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Options;

namespace API.BackgroundServices;

public sealed class MatchAnalyticsWorker(IServiceScopeFactory scopes, IOptions<MatchHistoryBrokerOptions> options,
    ILogger<MatchAnalyticsWorker> logger) : BackgroundService
{
    private const string ResultType = "student.match-analytics.completed.v1";
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var settings = options.Value;
        if (!settings.Enabled || !settings.ReceiveAnalytics) return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var factory = new ConnectionFactory { Uri = new Uri(settings.ConnectionUri), AutomaticRecoveryEnabled = false };
                await using var connection = await factory.CreateConnectionAsync(ct);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
                await channel.BasicQosAsync(0, 1, false, ct);
                var consumer = new AsyncEventingBasicConsumer(channel);
                var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                consumer.ReceivedAsync += async (_, args) =>
                {
                    try
                    {
                        if (await StoreAsync(args, settings.EnvironmentName, ct))
                            await channel.BasicAckAsync(args.DeliveryTag, false, ct);
                        else
                        {
                            logger.LogWarning("Unmatched analytics receipt sent to the dead-letter queue");
                            await channel.BasicRejectAsync(args.DeliveryTag, false, ct);
                        }
                    }
                    catch (Exception ex)
                    {
                        // Closing the channel redelivers unacknowledged receipts.
                        failed.TrySetException(ex);
                    }
                };
                await channel.BasicConsumeAsync("sprintlabs.backend-results", false, consumer, ct);
                while (channel.IsOpen && connection.IsOpen && !ct.IsCancellationRequested)
                    await await Task.WhenAny(failed.Task, Task.Delay(2000, ct));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                logger.LogWarning("Analytics receiver unavailable. FailureType: {FailureType}", error.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
        }
    }

    private async Task<bool> StoreAsync(BasicDeliverEventArgs args, string environment, CancellationToken ct)
    {
        if (args.Body.Length > 1024 * 1024 || args.RoutingKey != ResultType) return false;
        JsonElement result;
        try { result = JsonSerializer.Deserialize<JsonElement>(args.Body.Span); }
        catch (JsonException) { return false; }
        if (result.ValueKind != JsonValueKind.Object) return false;
        string? Field(string key) => result.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String
            ? field.GetString() : null;
        var id = Field("eventId");
        if (Field("eventType") != ResultType || Field("environment") != environment ||
            !Guid.TryParseExact(id, "D", out _) || args.BasicProperties.MessageId != id ||
            !long.TryParse(Field("matchId"), NumberStyles.None, CultureInfo.InvariantCulture, out var match) ||
            !long.TryParse(Field("playerProfileId"), NumberStyles.None, CultureInfo.InvariantCulture, out var player) ||
            !result.TryGetProperty("mastery", out var mastery) || mastery.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("diagnoses", out var diagnoses) || diagnoses.ValueKind != JsonValueKind.Array)
            return false;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var query = db.MatchHistoryOutboxMessages.Where(row =>
            row.Id == id && row.MatchId == match && row.PlayerProfileId == player);
        var json = result.GetRawText();
        var now = DateTime.UtcNow;
        var changed = await query.Where(row => row.AnalyticsResultJson == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AnalyticsResultJson, json)
                .SetProperty(row => row.AnalyticsReceivedAtUtc, now), ct);
        if (changed == 1) return true;
        var existing = await query.Select(row => row.AnalyticsResultJson).SingleOrDefaultAsync(ct);
        return existing == json;
    }
}
