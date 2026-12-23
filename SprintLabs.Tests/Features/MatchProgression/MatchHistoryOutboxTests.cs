using System.Text.Json;
using Domain.Enums;
using Domain.Models;
using FluentAssertions;
using Infrastructure.DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shared.Exceptions;

namespace Compass.Tests.Features.MatchProgression;

public class MatchHistoryOutboxTests
{
    [Fact]
    public async Task Completion_persists_one_ordered_event_per_human_and_replay_keeps_the_original_events()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        using var f = new ProgressionFixture(new SqliteContext(options));
        await f.Context.Database.EnsureCreatedAsync();
        await f.SeedAsync();
        var match = await f.Matches.RegisterAsync(f.Registration(totalPlayers: 3), default);
        await f.Matches.CompleteAsync(match.MatchId, f.Completion(), default);

        var payloads = await ReadPayloads(connection);
        payloads.Should().HaveCount(2, "only the two registered humans produce events, not the bot slot");
        var events = payloads.Select(x => JsonDocument.Parse(x).RootElement.Clone()).ToList();
        events.Select(x => x.GetProperty("playerProfileId").GetString()).Should().BeEquivalentTo("101", "102");
        foreach (var message in events)
        {
            message.GetProperty("matchId").GetString().Should().Be(match.MatchId.ToString());
            message.GetProperty("eventType").GetString().Should().Be("student.question-history.recorded.v1");
            message.GetProperty("schemaVersion").GetInt32().Should().Be(1);
            Guid.TryParse(message.GetProperty("eventId").GetString(), out _).Should().BeTrue();
        }
        var first = events.Single(x => x.GetProperty("playerProfileId").GetString() == "101");
        var answers = first.GetProperty("answers").EnumerateArray().ToList();
        answers.Select(x => x.GetProperty("sequence").GetInt32()).Should().Equal(1, 2, 3, 4);
        answers.Select(x => x.GetProperty("isCorrect").GetBoolean()).Should().Equal(true, true, false, true);
        answers.Should().OnlyContain(x => x.GetProperty("elapsedSeconds").GetDecimal() == 1m);
        answers.Should().OnlyContain(x => x.GetProperty("response").ValueKind == JsonValueKind.Null);
        answers.Should().OnlyContain(x => x.GetProperty("timedOut").ValueKind == JsonValueKind.Null);
        events.Single(x => x.GetProperty("playerProfileId").GetString() == "102")
            .GetProperty("answers").GetArrayLength().Should().Be(0);
        payloads.Should().OnlyContain(x => !x.Contains("example.com") && !x.Contains("User 1"));

        await f.Matches.CompleteAsync(match.MatchId, new(), default);
        (await ReadPayloads(connection)).Should().BeEquivalentTo(payloads);
        f.Context.Players.Single(x => x.Id == 101).TotalMatches.Should().Be(1);
    }

    [Fact]
    public async Task Failed_completion_rolls_back_match_rewards_and_outgoing_history_together()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var interceptor = new FailAfterCompletionSave();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection)
            .AddInterceptors(interceptor).Options;
        using var f = new ProgressionFixture(new SqliteContext(options));
        await f.Context.Database.EnsureCreatedAsync();
        await f.SeedAsync();
        var match = await f.Matches.RegisterAsync(f.Registration(), default);
        interceptor.Fail = true;
        await Assert.ThrowsAsync<GenericException>(() => f.Matches.CompleteAsync(match.MatchId, f.Completion(), default));

        (await ReadPayloads(connection)).Should().BeEmpty();
        using var verify = new SqliteContext(options);
        verify.MatchRewardResults.Should().BeEmpty();
        verify.Matches.Single().Status.Should().Be(MatchStatus.Started);
    }

    private static async Task<List<string>> ReadPayloads(SqliteConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT PayloadJson FROM MatchHistoryOutboxMessages ORDER BY PlayerProfileId";
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
        return rows;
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

    private sealed class FailAfterCompletionSave : SaveChangesInterceptor
    {
        public bool Fail { get; set; }
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData,
            int result, CancellationToken cancellationToken = default)
        {
            if (Fail && eventData.Context!.ChangeTracker.Entries<MatchRewardResult>().Any())
                throw new DbUpdateException("Injected failure after SQL writes, before commit.");
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }
    }
}
