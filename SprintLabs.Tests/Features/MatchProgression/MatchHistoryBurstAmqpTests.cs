using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Domain.Models;
using Infrastructure.DataAccess;
using Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Shared.Options;
using Shared.Requests;
using Xunit.Abstractions;

namespace Compass.Tests.Features.MatchProgression;

public class MatchHistoryBurstAmqpTests(ITestOutputHelper output)
{
    [LocalRabbitMqFact]
    public async Task Ten_simultaneous_thirty_player_completions_publish_300_immutable_histories()
    {
        var settings = new MatchHistoryBrokerOptions { Enabled = true, EnvironmentName = "integration",
            Exchange = "history-burst-" + Guid.NewGuid().ToString("N"),
            ConnectionUri = Environment.GetEnvironmentVariable("SPRINTLAB_TEST_AMQP_URI")! };
        var queue = settings.Exchange + ".diagnostics";
        var failedExchange = settings.Exchange + ".failed";
        var failedQueue = failedExchange + ".queue";
        await using var control = await new ConnectionFactory { Uri = new(settings.ConnectionUri) }.CreateConnectionAsync();
        await using var channel = await control.CreateChannelAsync();
        var quorum = new Dictionary<string, object?> { ["x-queue-type"] = "quorum" };
        await channel.ExchangeDeclareAsync(settings.Exchange, ExchangeType.Topic, durable: true);
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: quorum);
        await channel.QueueBindAsync(queue, settings.Exchange, settings.RoutingKey);
        await channel.ExchangeDeclareAsync(failedExchange, ExchangeType.Topic, durable: true);
        await channel.QueueDeclareAsync(failedQueue, durable: true, exclusive: false, autoDelete: false, arguments: quorum);
        await channel.QueueBindAsync(failedQueue, failedExchange, "#");
        var dbPath = Path.Combine(Path.GetTempPath(), "history-burst-" + Guid.NewGuid().ToString("N") + ".db");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(
            new SqliteConnectionStringBuilder { DataSource = dbPath, Pooling = false, DefaultTimeout = 60 }.ToString()).Options;
        var evidencePath = Environment.GetEnvironmentVariable("SPRINTLAB_BURST_EVIDENCE_PATH");
        var succeeded = false;
        try
        {
            await using var db = new BurstContext(options);
            await db.Database.EnsureCreatedAsync();
            var players = Enumerable.Range(1001, 300).Select(x => (long)x).ToList();
            foreach (var id in players)
            {
                db.Users.Add(new User { Id = id, Name = "Synthetic", UserName = $"burst{id}@example.test",
                    Email = $"burst{id}@example.test", NormalizedEmail = $"BURST{id}@EXAMPLE.TEST" });
                db.Players.Add(new Player { Id = id, UserId = id, Name = "Synthetic", Email = $"burst{id}@example.test" });
            }
            await db.SaveChangesAsync();
            var matches = new Dictionary<long, List<long>>();
            foreach (var roster in players.Chunk(30))
            {
                var id = (await Service(db).RegisterAsync(new RegisterMatchRequest {
                    MatchCode = Guid.NewGuid().ToString(), MatchType = "Ranked", TotalPlayers = 30,
                    PlayerProfileIds = roster.ToList(), StartedAt = DateTime.UtcNow.AddMinutes(-1) }, default)).MatchId;
                matches.Add(id, roster.ToList());
            }

            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var completionWatch = Stopwatch.StartNew();
            var tasks = matches.Select(match => Task.Run(async () => {
                await start.Task;
                await using var ownDb = new BurstContext(options);
                await Service(ownDb).CompleteAsync(match.Key, Completion(match.Value), default);
            })).ToArray();
            start.SetResult();
            await Task.WhenAll(tasks);
            completionWatch.Stop();
            db.ChangeTracker.Clear(); // Other request scopes committed these matches.
            var messages = await db.MatchHistoryOutboxMessages.AsNoTracking().ToListAsync();
            Assert.Equal(300, messages.Count);
            Assert.Equal(300, messages.Select(x => x.Id).Distinct().Count());
            Assert.Equal(300, messages.Select(x => x.PlayerProfileId).Distinct().Count());
            Assert.Equal(10, messages.GroupBy(x => x.MatchId).Count(x => x.Count() == 30));
            Assert.All(messages, x => Assert.Null(x.PublishedAtUtc));

            // Replay all ten completions before publishing; snapshot IDs/body must stay unchanged.
            foreach (var id in matches.Keys) await Service(db).CompleteAsync(id, new(), default);
            Assert.Equal(messages.Select(x => x.PayloadJson).Order(),
                (await db.MatchHistoryOutboxMessages.AsNoTracking().Select(x => x.PayloadJson).ToListAsync()).Order());

            await using var publisher = new RabbitMqMatchHistoryPublisher(Options.Create(settings));
            var dispatcher = new MatchHistoryOutboxDispatcher(db, publisher, Options.Create(settings),
                TimeProvider.System, NullLogger<MatchHistoryOutboxDispatcher>.Instance);
            var publishWatch = Stopwatch.StartNew();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(120));
            while (await dispatcher.DispatchOneAsync(deadline.Token)) { }
            publishWatch.Stop();
            Assert.Equal(300, await db.MatchHistoryOutboxMessages.CountAsync(x => x.PublishedAtUtc != null));
            Assert.Equal(300u, (await channel.QueueDeclarePassiveAsync(queue)).MessageCount);
            var payloadBytes = messages.Sum(x => Encoding.UTF8.GetByteCount(x.PayloadJson));
            output.WriteLine($"300 events / 6,000 answers; completion {completionWatch.Elapsed.TotalSeconds:F3}s; " +
                $"confirmed publication {publishWatch.Elapsed.TotalSeconds:F3}s; {payloadBytes} payload bytes.");
            if (!string.IsNullOrWhiteSpace(evidencePath))
                await File.WriteAllTextAsync(evidencePath, JsonSerializer.Serialize(new {
                    exchange = settings.Exchange, queue, failedExchange, failedQueue,
                    completionSeconds = completionWatch.Elapsed.TotalSeconds,
                    publicationSeconds = publishWatch.Elapsed.TotalSeconds, payloadBytes,
                    events = messages.Select(x => JsonDocument.Parse(x.PayloadJson).RootElement.Clone()) }));
            succeeded = true;
        }
        finally
        {
            // Delete only this test's known temporary DB, never a checkout/worktree.
            if (File.Exists(dbPath)) File.Delete(dbPath);
            if (!succeeded || string.IsNullOrWhiteSpace(evidencePath))
            {
                await channel.QueueDeleteAsync(queue); await channel.QueueDeleteAsync(failedQueue);
                await channel.ExchangeDeleteAsync(settings.Exchange); await channel.ExchangeDeleteAsync(failedExchange);
            }
        }

        MatchProgressionService Service(ApplicationDbContext db) => new(db, new Infrastructure.Services.XpCalculationService(),
            new Infrastructure.Services.LevelProgressionService(), new Infrastructure.Services.RpRankCalculationService(), Options.Create(settings));
    }

    private static CompleteMatchRequest Completion(List<long> players) => new() {
        MatchType = "Ranked", EndedAt = DateTime.UtcNow,
        Players = players.Select((id, index) => new MatchPlayerResultRequest {
            PlayerProfileId = id, Position = index + 1, CorrectAnswers = 10, WrongAnswers = 10, MaxStreak = 1,
            AnswerTimeTotalMs = 20000, QuestionTimeTotalMs = 200000 }).ToList(),
        QuestionResults = players.SelectMany(id => Enumerable.Range(0, 20).Select(index => new MatchAnswerRequest {
            PlayerProfileId = id, QuestionType = "MCQ", IsCorrect = index % 2 == 0,
            AnswerTimeMs = 1000, QuestionTimeMs = 10000,
            StreakBeforeAnswer = index % 2, StreakAfterAnswer = index % 2 == 0 ? 1 : 0 })).ToList()
    };

    private sealed class BurstContext(DbContextOptions<ApplicationDbContext> options) : ApplicationDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            foreach (var property in builder.Model.GetEntityTypes().SelectMany(x => x.GetProperties()))
                if (property.GetDefaultValueSql() == "CURRENT_TIMESTAMP(6)") property.SetDefaultValueSql("CURRENT_TIMESTAMP");
        }
    }
}
