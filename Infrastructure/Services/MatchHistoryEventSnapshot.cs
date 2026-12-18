using System.Globalization;
using System.Text.Json;
using Domain.Models;
using Shared.Options;
using Shared.Requests;

namespace Infrastructure.Services;

internal static class MatchHistoryEventSnapshot
{
    // This is an AMQP JSON body, never embedded in HTML. Avoid up to sixfold
    // HTML-character escaping expansion of valid large fill-blank histories.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static MatchHistoryOutboxMessage Create(Match match, MatchPlayerResultRequest player,
        CompleteMatchRequest request, string environmentName, DateTime now)
    {
        var message = new MatchHistoryOutboxMessage
        {
            MatchId = match.Id, PlayerProfileId = player.PlayerProfileId,
            CreatedAtUtc = now, NextAttemptAtUtc = now
        };
        message.PayloadJson = JsonSerializer.Serialize(new
        {
            eventId = message.Id,
            eventType = MatchHistoryBrokerOptions.EventType,
            schemaVersion = 1,
            source = "sprintlabs.backend",
            environment = environmentName,
            occurredAtUtc = now,
            matchId = Id(match.Id),
            playerProfileId = Id(player.PlayerProfileId),
            match = new
            {
                match.MatchCode, match.MirrorRoomId,
                matchType = match.MatchType.ToString(),
                communityId = match.CommunityId.HasValue ? Id(match.CommunityId.Value) : null,
                startedAtUtc = DateTime.SpecifyKind(match.StartedAt, DateTimeKind.Utc),
                endedAtUtc = request.EndedAt,
                match.TotalPlayers
            },
            result = new
            {
                player.Position, isWinner = player.Position == 1,
                player.CorrectAnswers, player.WrongAnswers, player.MaxStreak,
                player.AnswerTimeTotalMs, player.QuestionTimeTotalMs
            },
            answers = request.QuestionResults.Where(x => x.PlayerProfileId == player.PlayerProfileId)
                .Select((answer, index) => new
                {
                    sequence = index + 1,
                    questionId = answer.QuestionResponse?.QuestionId.ToString(),
                    legacyQuestionId = answer.QuestionId.HasValue ? Id(answer.QuestionId.Value) : null,
                    answer.QuestionType, answer.IsCorrect,
                    answer.AnswerTimeMs, answer.QuestionTimeMs,
                    elapsedSeconds = answer.AnswerTimeMs / 1000m,
                    allowedSeconds = answer.QuestionTimeMs / 1000m,
                    answer.StreakBeforeAnswer, answer.StreakAfterAnswer,
                    // These facts are not recorded by the current match-completion contract.
                    timedOut = (bool?)null, stressTrigger = (int?)null, hintsUsed = (int?)null,
                    response = answer.QuestionResponse == null ? null : new
                    {
                        answer.QuestionResponse.SelectedChoiceId, answer.QuestionResponse.SelectedAnswer,
                        answer.QuestionResponse.AnswerText, answer.QuestionResponse.Ordering,
                        answer.QuestionResponse.Matching, answer.QuestionResponse.DragDrop
                    }
                })
        }, Json);
        return message;
    }

    private static string Id(long value) => value.ToString(CultureInfo.InvariantCulture);
}
