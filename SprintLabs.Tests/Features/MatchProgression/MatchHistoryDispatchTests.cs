using Domain.Models;
using Domain.Services;
using FluentAssertions;
using Infrastructure.DataAccess;
using Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shared.Options;

namespace Compass.Tests.Features.MatchProgression;

public class MatchHistoryDispatchTests
{
    [Fact]
    public async Task Broker_failure_keeps_the_event_then_retries_the_same_id_and_payload()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = Context(connection);
        await context.Database.EnsureCreatedAsync();
        using var f = new ProgressionFixture(context); await f.SeedAsync();
        var match = await f.Matches.RegisterAsync(f.Registration(), default);
        await f.Matches.CompleteAsync(match.MatchId, f.Completion(), default);
        // Keep this test to one delivery; other tests cover the full human roster.
        var eventId = await context.MatchHistoryOutboxMessages.Select(x => x.Id).FirstAsync();
        await context.MatchHistoryOutboxMessages.Where(x => x.Id != eventId).ExecuteDeleteAsync();
        context.ChangeTracker.Clear();
        var clock = new Clock(DateTime.UtcNow.AddMinutes(1));
        var publisher = new Publisher { Fail = true };
        var dispatcher = Dispatcher(context, publisher, clock);

        (await dispatcher.DispatchOneAsync(default)).Should().BeTrue();
        var failed = await context.MatchHistoryOutboxMessages.AsNoTracking().SingleAsync();
        failed.PublishedAtUtc.Should().BeNull();
        failed.Attempts.Should().Be(1);
        failed.LeaseId.Should().BeNull();
        failed.NextAttemptAtUtc.Should().BeAfter(clock.Now);
        failed.LastFailureType.Should().Be(nameof(IOException));
        (await dispatcher.DispatchOneAsync(default)).Should().BeFalse();

        clock.Now = clock.Now.AddMinutes(10); publisher.Fail = false;
        (await dispatcher.DispatchOneAsync(default)).Should().BeTrue();
        var sent = await context.MatchHistoryOutboxMessages.AsNoTracking().SingleAsync();
        sent.PublishedAtUtc.Should().Be(clock.Now);
        sent.Attempts.Should().Be(2);
        publisher.Messages.Should().HaveCount(2);
        publisher.Messages[0].Should().Be(publisher.Messages[1]);
        (await dispatcher.DispatchOneAsync(default)).Should().BeFalse();
    }

    [Fact]
    public async Task Failure_to_record_a_confirmed_publish_retries_with_the_original_identity()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = Context(connection);
        await context.Database.EnsureCreatedAsync();
        using var f = new ProgressionFixture(context); await f.SeedAsync();
        var match = await f.Matches.RegisterAsync(f.Registration(), default);
        await f.Matches.CompleteAsync(match.MatchId, f.Completion(), default);
        var eventId = await context.MatchHistoryOutboxMessages.Select(x => x.Id).FirstAsync();
        await context.MatchHistoryOutboxMessages.Where(x => x.Id != eventId).ExecuteDeleteAsync();
        context.ChangeTracker.Clear();
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER FailPublish BEFORE UPDATE OF PublishedAtUtc " +
            "ON MatchHistoryOutboxMessages WHEN NEW.PublishedAtUtc IS NOT NULL " +
            "BEGIN SELECT RAISE(ABORT, 'injected acknowledgement save failure'); END");
        var clock = new Clock(DateTime.UtcNow.AddMinutes(1));
        var publisher = new Publisher();
        var dispatcher = Dispatcher(context, publisher, clock);

        (await dispatcher.DispatchOneAsync(default)).Should().BeTrue();
        (await context.MatchHistoryOutboxMessages.AsNoTracking().SingleAsync()).PublishedAtUtc.Should().BeNull();
        await context.Database.ExecuteSqlRawAsync("DROP TRIGGER FailPublish");
        clock.Now = clock.Now.AddMinutes(10);
        (await dispatcher.DispatchOneAsync(default)).Should().BeTrue();
        publisher.Messages.Should().HaveCount(2);
        publisher.Messages[0].Should().Be(publisher.Messages[1]);
        (await context.MatchHistoryOutboxMessages.AsNoTracking().SingleAsync()).PublishedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task A_second_dispatcher_cannot_send_an_event_while_its_lease_is_owned()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = Context(connection);
        await context.Database.EnsureCreatedAsync();
        using var f = new ProgressionFixture(context); await f.SeedAsync();
        var match = await f.Matches.RegisterAsync(f.Registration(), default);
        await f.Matches.CompleteAsync(match.MatchId, f.Completion(), default);
        var eventId = await context.MatchHistoryOutboxMessages.Select(x => x.Id).FirstAsync();
        await context.MatchHistoryOutboxMessages.Where(x => x.Id != eventId).ExecuteDeleteAsync();
        context.ChangeTracker.Clear();
        var clock = new Clock(DateTime.UtcNow.AddMinutes(1));
        var otherPublisher = new Publisher();
        await using var otherContext = Context(connection);
        var other = Dispatcher(otherContext, otherPublisher, clock);
        var publisher = new Publisher { DuringPublish = async () =>
            (await other.DispatchOneAsync(default)).Should().BeFalse() };

        (await Dispatcher(context, publisher, clock).DispatchOneAsync(default)).Should().BeTrue();
        otherPublisher.Messages.Should().BeEmpty();
        publisher.Messages.Should().ContainSingle();
    }

    [Fact]
    public async Task Expired_crashed_worker_lease_is_recoverable()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = Context(connection);
        await context.Database.EnsureCreatedAsync();
        using var f = new ProgressionFixture(context); await f.SeedAsync();
        var match = await f.Matches.RegisterAsync(f.Registration(), default);
        await f.Matches.CompleteAsync(match.MatchId, f.Completion(), default);
        var clock = new Clock(DateTime.UtcNow.AddMinutes(1));
        var expired = clock.Now.AddSeconds(-1);
        await context.MatchHistoryOutboxMessages.ExecuteUpdateAsync(x => x
            .SetProperty(m => m.LeaseId, "crashed-worker")
            .SetProperty(m => m.LeaseUntilUtc, expired));
        context.ChangeTracker.Clear();
        var publisher = new Publisher();
        (await Dispatcher(context, publisher, clock).DispatchOneAsync(default)).Should().BeTrue();
        publisher.Messages.Should().ContainSingle();
        (await context.MatchHistoryOutboxMessages.AsNoTracking().CountAsync(x => x.PublishedAtUtc != null)).Should().Be(1);
    }

    private static MatchHistoryOutboxDispatcher Dispatcher(ApplicationDbContext context,
        IMatchHistoryEventPublisher publisher, TimeProvider clock) => new(context, publisher,
        Options.Create(new MatchHistoryBrokerOptions()), clock, NullLogger<MatchHistoryOutboxDispatcher>.Instance);

    private static ApplicationDbContext Context(SqliteConnection connection) =>
        new SqliteContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private sealed class Clock(DateTime now) : TimeProvider
    {
        public DateTime Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => new(Now, TimeSpan.Zero);
    }

    private sealed class Publisher : IMatchHistoryEventPublisher
    {
        public bool Fail { get; set; }
        public Func<Task>? DuringPublish { get; set; }
        public List<(string Id, string Payload)> Messages { get; } = new();
        public async Task PublishAsync(string id, string payload, CancellationToken ct)
        {
            Messages.Add((id, payload));
            if (DuringPublish != null) await DuringPublish();
            if (Fail) throw new IOException("Simulated broker failure, containing private connection details.");
        }
    }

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
