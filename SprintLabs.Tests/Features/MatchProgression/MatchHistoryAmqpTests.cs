using System.Text.Json;
using FluentAssertions;
using Infrastructure.DataAccess;
using Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Shared.Options;

namespace Compass.Tests.Features.MatchProgression;

public class MatchHistoryAmqpTests
{
    [LocalRabbitMqFact]
    public async Task Mandatory_unroutable_publish_is_not_reported_as_success()
    {
        var options = OptionsFor("history-unroutable-" + Guid.NewGuid().ToString("N"));
        await using var connection = await new ConnectionFactory { Uri = new(options.ConnectionUri) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, durable: true);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await using var publisher = new RabbitMqMatchHistoryPublisher(Options.Create(options));
            var error = await Assert.ThrowsAsync<PublishReturnException>(() =>
                publisher.PublishAsync(Guid.NewGuid().ToString(), "{}", timeout.Token));
            error.IsReturn.Should().BeTrue();
        }
        finally { await channel.ExchangeDeleteAsync(options.Exchange); }
    }

    [LocalRabbitMqFact]
    public async Task Completed_match_outbox_publishes_persistent_events_to_a_real_local_quorum_queue()
    {
        var options = OptionsFor("history-integration-" + Guid.NewGuid().ToString("N"));
        var queue = options.Exchange + ".diagnostics";
        var failedExchange = options.Exchange + ".failed";
        var failedQueue = failedExchange + ".queue";
        await using var connection = await new ConnectionFactory { Uri = new(options.ConnectionUri) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        var quorum = new Dictionary<string, object?> { ["x-queue-type"] = "quorum" };
        await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, durable: true);
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: quorum);
        await channel.QueueBindAsync(queue, options.Exchange, options.RoutingKey);
        await channel.ExchangeDeclareAsync(failedExchange, ExchangeType.Topic, durable: true);
        await channel.QueueDeclareAsync(failedQueue, durable: true, exclusive: false, autoDelete: false, arguments: quorum);
        await channel.QueueBindAsync(failedQueue, failedExchange, "#");
        var evidencePath = Environment.GetEnvironmentVariable("SPRINTLAB_AMQP_EVIDENCE_PATH");
        try
        {
            await using var db = new SqliteConnection("Data Source=:memory:"); await db.OpenAsync();
            using var f = new ProgressionFixture(new SqliteContext(
                new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(db).Options));
            await f.Context.Database.EnsureCreatedAsync(); await f.SeedAsync();
            var registered = await f.Matches.RegisterAsync(f.Registration(totalPlayers: 3), default);
            var completion = new MatchProgressionService(f.Context, new Infrastructure.Services.XpCalculationService(),
                new Infrastructure.Services.LevelProgressionService(), new Infrastructure.Services.RpRankCalculationService(),
                Options.Create(options));
            await completion.CompleteAsync(registered.MatchId, f.Completion(), default);
            await using var publisher = new RabbitMqMatchHistoryPublisher(Options.Create(options));
            var dispatcher = new MatchHistoryOutboxDispatcher(f.Context,
                publisher, Options.Create(options),
                TimeProvider.System, NullLogger<MatchHistoryOutboxDispatcher>.Instance);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            while (await dispatcher.DispatchOneAsync(timeout.Token)) { }
            var messages = await f.Context.MatchHistoryOutboxMessages.AsNoTracking().ToListAsync();
            messages.Should().HaveCount(2);
            messages.Should().OnlyContain(x => x.PublishedAtUtc != null);
            (await channel.QueueDeclarePassiveAsync(queue)).MessageCount.Should().Be(2);
            if (!string.IsNullOrWhiteSpace(evidencePath))
                await File.WriteAllTextAsync(evidencePath, JsonSerializer.Serialize(new
                {
                    exchange = options.Exchange, queue, failedExchange, failedQueue,
                    events = messages.Select(x => JsonDocument.Parse(x.PayloadJson).RootElement.Clone())
                }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            // Optional cross-language evidence leaves ONLY these isolated local queues
            // for the Python test, which owns their subsequent cleanup.
            if (string.IsNullOrWhiteSpace(evidencePath))
            {
                await channel.QueueDeleteAsync(queue); await channel.QueueDeleteAsync(failedQueue);
                await channel.ExchangeDeleteAsync(options.Exchange); await channel.ExchangeDeleteAsync(failedExchange);
            }
        }
    }

    private static MatchHistoryBrokerOptions OptionsFor(string exchange) => new()
    {
        Enabled = true, EnvironmentName = "integration", Exchange = exchange,
        ConnectionUri = Environment.GetEnvironmentVariable("SPRINTLAB_TEST_AMQP_URI")!
    };

    private sealed class SqliteContext(DbContextOptions<ApplicationDbContext> options) : ApplicationDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            foreach (var property in builder.Model.GetEntityTypes().SelectMany(x => x.GetProperties()))
                if (property.GetDefaultValueSql() == "CURRENT_TIMESTAMP(6)") property.SetDefaultValueSql("CURRENT_TIMESTAMP");
        }
    }
}
