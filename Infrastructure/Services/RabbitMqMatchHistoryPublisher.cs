using System.Text;
using Domain.Services;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Shared.Options;

namespace Infrastructure.Services;

public sealed class RabbitMqMatchHistoryPublisher(IOptions<MatchHistoryBrokerOptions> options)
    : IMatchHistoryEventPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private IConnection? connection;
    private IChannel? channel;
    private bool disposed;

    public async Task PublishAsync(string eventId, string payloadJson, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var settings = options.Value;
            try
            {
                if (connection is not { IsOpen: true } || channel is not { IsOpen: true })
                {
                    await ResetAsync();
                    var factory = new ConnectionFactory
                    {
                        Uri = new Uri(settings.ConnectionUri),
                        AutomaticRecoveryEnabled = false, // The durable outbox owns retries.
                        RequestedConnectionTimeout = TimeSpan.FromSeconds(settings.PublishTimeoutSeconds),
                        ContinuationTimeout = TimeSpan.FromSeconds(settings.PublishTimeoutSeconds),
                        ClientProvidedName = "sprintlabs-match-history-publisher:" + settings.Exchange
                    };
                    connection = await factory.CreateConnectionAsync(ct);
                    channel = await connection.CreateChannelAsync(new CreateChannelOptions(
                        publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
                    // Deployment owns topology; verify it again on each new session.
                    await channel.ExchangeDeclarePassiveAsync(settings.Exchange, ct);
                }
                var properties = new BasicProperties
                {
                    MessageId = eventId, Type = MatchHistoryBrokerOptions.EventType,
                    ContentType = "application/json", ContentEncoding = "utf-8",
                    Persistent = true, AppId = "sprintlabs.backend"
                };
                // One shared channel, one confirmed send at a time. Never retry here:
                // a lost confirmation is ambiguous and must retain the outbox's ID.
                await channel.BasicPublishAsync(settings.Exchange, settings.RoutingKey,
                    mandatory: true, properties, Encoding.UTF8.GetBytes(payloadJson), ct);
            }
            catch
            {
                await ResetAsync();
                throw;
            }
        }
        finally { gate.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (disposed) return;
            disposed = true;
            await ResetAsync();
        }
        finally { gate.Release(); }
    }

    private async Task ResetAsync()
    {
        var oldChannel = channel;
        var oldConnection = connection;
        channel = null;
        connection = null;
        // Cleanup must not replace a publish/cancellation exception. Abort the
        // session locally before disposing so an unreachable peer cannot hold it.
        if (oldConnection != null)
        {
            try { await oldConnection.AbortAsync(TimeSpan.FromSeconds(5)); } catch { }
        }
        if (oldChannel != null)
        {
            try { await oldChannel.DisposeAsync(); } catch { }
        }
        if (oldConnection != null)
        {
            try { await oldConnection.DisposeAsync(); } catch { }
        }
    }
}
