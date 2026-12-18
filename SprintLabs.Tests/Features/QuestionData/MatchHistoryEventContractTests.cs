using System.Text.Json;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shared.Options;
using Shared.Requests;

namespace Compass.Tests.Features.QuestionData;

public class MatchHistoryEventContractTests
{
    [Fact]
    public async Task Large_valid_fill_blank_history_stays_within_receiver_limit_without_truncation()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question("FillBlank");
        await f.Service.PublishAsync(40, q, default);
        var service = new MatchProgressionService(f.Context, new Infrastructure.Services.XpCalculationService(),
            new Infrastructure.Services.LevelProgressionService(), new Infrastructure.Services.RpRankCalculationService(),
            Options.Create(new MatchHistoryBrokerOptions { EnvironmentName = "contract-test" }));
        var match = await service.RegisterAsync(new RegisterMatchRequest { MatchCode = Guid.NewGuid().ToString(),
            MatchType = "Ranked", TotalPlayers = 2, PlayerProfileIds = new() { 101, 102 },
            StartedAt = DateTime.UtcNow.AddMinutes(-1) }, default);
        var text = new string('<', 3000);
        var completion = new CompleteMatchRequest { MatchType = "Ranked", EndedAt = DateTime.UtcNow,
            Players = new() {
                new() { PlayerProfileId = 101, Position = 1, WrongAnswers = 1000,
                    AnswerTimeTotalMs = 1200000, QuestionTimeTotalMs = 10000000 },
                new() { PlayerProfileId = 102, Position = 2 } },
            QuestionResults = Enumerable.Range(0, 1000).Select(_ => new MatchAnswerRequest {
                PlayerProfileId = 101, QuestionType = "FillBlank", AnswerTimeMs = 1200, QuestionTimeMs = 10000,
                QuestionResponse = new() { QuestionId = q.QuestionId, PlayerId = 101, MatchId = match.MatchId,
                    TimeTakenSeconds = 1.2m, AnswerText = text } }).ToList() };
        var wireOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(completion, wireOptions).Length < 4 * 1024 * 1024);
        await service.CompleteAsync(match.MatchId, completion, default);
        var payload = await f.Context.MatchHistoryOutboxMessages.Where(x => x.PlayerProfileId == 101)
            .Select(x => x.PayloadJson).SingleAsync();
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(payload) < 16 * 1024 * 1024);
        using var json = JsonDocument.Parse(payload);
        Assert.Equal(1000, json.RootElement.GetProperty("answers").GetArrayLength());
        foreach (var answer in json.RootElement.GetProperty("answers").EnumerateArray())
            Assert.Equal(text, answer.GetProperty("response").GetProperty("answerText").GetString());
        if (Environment.GetEnvironmentVariable("SPRINTLAB_LARGE_CONTRACT_EVIDENCE_PATH") is { Length: > 0 } path)
            await File.WriteAllTextAsync(path, payload);
    }

    [Theory]
    [InlineData("MCQ")]
    [InlineData("TrueOrFalse")]
    [InlineData("FillBlank")]
    [InlineData("Ordering")]
    [InlineData("MatchingPairs")]
    [InlineData("DragAndDrop")]
    public async Task Completed_match_event_preserves_every_typed_response_and_shared_question_id(string type)
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question(type);
        if (type == "MCQ") q.Choices = new()
        {
            new() { ChoiceId = "shared-correct", ChoiceText = "Correct", IsCorrect = true },
            new() { ChoiceId = "shared-wrong", ChoiceText = "Other", IsCorrect = false }
        };
        await f.Service.PublishAsync(40, q, default);
        var service = new MatchProgressionService(f.Context, new Infrastructure.Services.XpCalculationService(),
            new Infrastructure.Services.LevelProgressionService(), new Infrastructure.Services.RpRankCalculationService(),
            Options.Create(new MatchHistoryBrokerOptions { EnvironmentName = "contract-test" }));
        var match = await service.RegisterAsync(new RegisterMatchRequest { MatchCode = "contract-" + Guid.NewGuid(),
            MatchType = "Ranked", TotalPlayers = 2, PlayerProfileIds = new() { 101, 102 },
            StartedAt = DateTime.UtcNow.AddMinutes(-1) }, default);
        var response = QuestionDataTypesTests.Response(q);
        response.MatchId = match.MatchId;
        if (type == "MCQ") response.SelectedChoiceId = "shared-correct";
        var completion = new CompleteMatchRequest
        {
            MatchType = "Ranked", EndedAt = DateTime.UtcNow,
            Players = new()
            {
                new() { PlayerProfileId = 101, Position = 1, CorrectAnswers = 1, MaxStreak = 1,
                    AnswerTimeTotalMs = 1200, QuestionTimeTotalMs = 10000 },
                new() { PlayerProfileId = 102, Position = 2 }
            },
            QuestionResults = new()
            {
                new() { PlayerProfileId = 101, QuestionType = type, IsCorrect = true,
                    AnswerTimeMs = 1200, QuestionTimeMs = 10000, StreakAfterAnswer = 1,
                    QuestionResponse = response }
            }
        };
        await service.CompleteAsync(match.MatchId, completion, default);
        var payload = await f.Context.MatchHistoryOutboxMessages.Where(x => x.PlayerProfileId == 101)
            .Select(x => x.PayloadJson).SingleAsync();
        using var json = JsonDocument.Parse(payload);
        var answer = json.RootElement.GetProperty("answers")[0];
        Assert.Equal(q.QuestionId.ToString(), answer.GetProperty("questionId").GetString());
        Assert.Equal(1.2m, answer.GetProperty("elapsedSeconds").GetDecimal());
        var typed = answer.GetProperty("response");
        Assert.Equal(response.SelectedChoiceId, typed.GetProperty("selectedChoiceId").GetString());
        Assert.Equal(response.SelectedAnswer, typed.GetProperty("selectedAnswer").Deserialize<bool?>());
        Assert.Equal(response.AnswerText, typed.GetProperty("answerText").GetString());
        var camelCase = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.Equal(JsonSerializer.SerializeToElement(response.Ordering, camelCase).GetRawText(), typed.GetProperty("ordering").GetRawText());
        Assert.Equal(JsonSerializer.SerializeToElement(response.Matching, camelCase).GetRawText(), typed.GetProperty("matching").GetRawText());
        Assert.Equal(JsonSerializer.SerializeToElement(response.DragDrop, camelCase).GetRawText(), typed.GetProperty("dragDrop").GetRawText());
        if (Environment.GetEnvironmentVariable("SPRINTLAB_BROKER_CONTRACT_EVIDENCE_DIRECTORY") is { Length: > 0 } evidence)
        {
            Directory.CreateDirectory(evidence);
            await File.WriteAllTextAsync(Path.Combine(evidence, type + ".json"),
                JsonSerializer.Serialize(json.RootElement, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
