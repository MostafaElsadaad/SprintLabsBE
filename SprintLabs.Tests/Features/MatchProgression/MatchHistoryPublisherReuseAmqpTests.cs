using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Infrastructure.Services;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Shared.Options;

namespace Compass.Tests.Features.MatchProgression;

public class MatchHistoryPublisherReuseAmqpTests
{
    [LocalRabbitMqFact]
    public async Task Concurrent_publications_reuse_one_connection_and_channel_and_dispose_them()
    {
        var options = Settings();
        using var management = Management();
        await using var control = await new ConnectionFactory { Uri = new(options.ConnectionUri) }.CreateConnectionAsync();
        await using var channel = await control.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, durable: true);
        var queue = options.Exchange + ".queue";
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(queue, options.Exchange, options.RoutingKey);
        var publisher = new RabbitMqMatchHistoryPublisher(Options.Create(options));
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await Task.WhenAll(Enumerable.Range(0, 30).Select(_ =>
                publisher.PublishAsync(Guid.NewGuid().ToString(), "{}", timeout.Token)));
            var connections = await WaitForPublisherConnections(management, options.Exchange, 1);
            var connection = Assert.Single(connections);
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                publisher.PublishAsync("cancelled-before-send", "{}", cancelled.Token));
            Assert.Equal(connection.GetProperty("name").GetString(),
                Assert.Single(await PublisherConnections(management, options.Exchange)).GetProperty("name").GetString());
            var channels = await management.GetFromJsonAsync<List<JsonElement>>("api/channels");
            Assert.Single(channels!, x => x.GetProperty("connection_details").GetProperty("name").GetString()
                == connection.GetProperty("name").GetString());
            Assert.Equal(30u, (await channel.QueueDeclarePassiveAsync(queue)).MessageCount);
            var disposable = Assert.IsAssignableFrom<IAsyncDisposable>(publisher);
            await disposable.DisposeAsync();
            Assert.Empty(await WaitForPublisherConnections(management, options.Exchange, 0));
            await Assert.ThrowsAsync<ObjectDisposedException>(() => publisher.PublishAsync("unused", "{}", timeout.Token));
        }
        finally
        {
            if ((object)publisher is IAsyncDisposable disposable) await disposable.DisposeAsync();
            await channel.QueueDeleteAsync(queue);
            await channel.ExchangeDeleteAsync(options.Exchange);
        }
    }

    [LocalRabbitMqFact]
    public async Task Broker_closed_connection_and_mandatory_return_recover_on_next_attempt()
    {
        var options = Settings();
        using var management = Management();
        await using var control = await new ConnectionFactory { Uri = new(options.ConnectionUri) }.CreateConnectionAsync();
        await using var channel = await control.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, durable: true);
        var queue = options.Exchange + ".queue";
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false);
        var publisher = new RabbitMqMatchHistoryPublisher(Options.Create(options));
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var id = Guid.NewGuid().ToString();
            await Assert.ThrowsAsync<PublishReturnException>(() => publisher.PublishAsync(id, "{}", timeout.Token));
            await channel.QueueBindAsync(queue, options.Exchange, options.RoutingKey);
            await publisher.PublishAsync(id, "{}", timeout.Token);
            var connection = Assert.Single(await WaitForPublisherConnections(management, options.Exchange, 1));
            var name = connection.GetProperty("name").GetString()!;
            using var closed = await management.DeleteAsync("api/connections/" + Uri.EscapeDataString(name));
            closed.EnsureSuccessStatusCode();
            Assert.Empty(await WaitForPublisherConnections(management, options.Exchange, 0));
            await publisher.PublishAsync(Guid.NewGuid().ToString(), "{}", timeout.Token);
            var replacement = Assert.Single(await WaitForPublisherConnections(management, options.Exchange, 1));
            Assert.NotEqual(name, replacement.GetProperty("name").GetString());
            Assert.Equal(2u, (await channel.QueueDeclarePassiveAsync(queue)).MessageCount);
            // A deleted exchange closes the publisher's channel, not its control connection.
            await channel.ExchangeDeleteAsync(options.Exchange);
            var retryId = Guid.NewGuid().ToString();
            Assert.NotNull(await Record.ExceptionAsync(() => publisher.PublishAsync(retryId, "{}", timeout.Token)));
            await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, durable: true);
            await channel.QueueBindAsync(queue, options.Exchange, options.RoutingKey);
            await publisher.PublishAsync(retryId, "{}", timeout.Token);
            Assert.Equal(3u, (await channel.QueueDeclarePassiveAsync(queue)).MessageCount);
        }
        finally
        {
            if ((object)publisher is IAsyncDisposable disposable) await disposable.DisposeAsync();
            await channel.QueueDeleteAsync(queue);
            await channel.ExchangeDeleteAsync(options.Exchange);
        }
    }

    private static MatchHistoryBrokerOptions Settings() => new()
    {
        Enabled = true, EnvironmentName = "integration", Exchange = "history-reuse-" + Guid.NewGuid().ToString("N"),
        ConnectionUri = Environment.GetEnvironmentVariable("SPRINTLAB_TEST_AMQP_URI")!
    };

    private static HttpClient Management()
    {
        var uri = new Uri(Environment.GetEnvironmentVariable("SPRINTLAB_TEST_RABBITMQ_MANAGEMENT_URI")!);
        Assert.True(uri.IsLoopback && uri.Scheme == "http");
        var credentials = new Uri(Environment.GetEnvironmentVariable("SPRINTLAB_TEST_AMQP_URI")!).UserInfo;
        var client = new HttpClient { BaseAddress = uri, Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.UnescapeDataString(credentials))));
        return client;
    }

    private static async Task<List<JsonElement>> PublisherConnections(HttpClient management, string exchange) =>
        (await management.GetFromJsonAsync<List<JsonElement>>("api/connections"))!
        .Where(x => x.GetProperty("client_properties").TryGetProperty("connection_name", out var name)
            && name.GetString() == "sprintlabs-match-history-publisher:" + exchange).ToList();

    private static async Task<List<JsonElement>> WaitForPublisherConnections(HttpClient management, string exchange, int count)
    {
        // The management plugin's statistics database is eventually consistent.
        var deadline = DateTime.UtcNow.AddSeconds(15);
        List<JsonElement> connections;
        do
        {
            connections = await PublisherConnections(management, exchange);
            if (connections.Count == count) return connections;
            await Task.Delay(100);
        } while (DateTime.UtcNow < deadline);
        return connections;
    }
}
