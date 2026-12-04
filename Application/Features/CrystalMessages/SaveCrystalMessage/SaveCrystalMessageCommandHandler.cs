using System.Net;
using System.Text.RegularExpressions;
using Application.Features.CrystalMessages.Common;
using Domain.Models;
using Domain.Repositories;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Exceptions;

namespace Application.Features.CrystalMessages.SaveCrystalMessage;

public sealed class SaveCrystalMessageCommandHandler(IBaseRepository<CrystalMessage> messages, IUserService users)
    : IRequestHandler<SaveCrystalMessageCommand, CrystalMessageDto>
{
    private static readonly HashSet<string> EventKeys = new(StringComparer.Ordinal)
    {
        "Activation", "PowerUpTime", "WaitingMovement", "LowRoll", "HighRoll", "CorrectAnswer", "IncorrectAnswer",
        "CorrectStreak", "IncorrectStreak", "MonsterWon", "SmallCatLost", "MonsterLost", "MineEarned", "MineUse",
        "SkipEarned", "SkipUse", "SkipUsed", "BecameFirst", "Overtook", "Overtaken", "LateLastIncorrect",
        "LateFirstCorrect", "LateFirstIncorrect",
        "AnotherPlayerAnsweredText", "PowerUpTakenText", "ShieldPlayer Swaping", "ShieldSkip Turn",
        "ShieldMoving Back", "ShieldSlow Move", "ShieldPlayer", "FogText",
        "SwapPlayerText", "DoubleXPPowerUpText", "PlayerSwapPowerUpText", "LandMinePlantedText",
        "PlayerSkipPowerUpText", "TimePowerUpText", "EasyPowerUpText", "NoMoveText",
        "MoveBackText", "SlowMoveText", "DecreaseTimeText", "StageReadyToMoveText",
        "StagePlayersMovingText", "StagePlayersTrapText", "StagePlayersCutSceneText", "StagePlayersBrawlText",
        "StagePlayersQuestioningText", "StageWaitRollDiceText", "StageWaitOthersText", "StageWaitPlayersQuestioningText",
        "MissionCompletedText", "PowerUpOnYouText", "PowerUpOnOtherText", "FinishLineText",
    };

    public async Task<CrystalMessageDto> Handle(SaveCrystalMessageCommand command, CancellationToken cancellationToken)
    {
        await CrystalMessageAuthorization.RequirePlatformAdmin(users, command.UserId);

        var eventKey = command.Message.EventKey?.Trim();
        if (eventKey == null || !EventKeys.Contains(eventKey))
            throw Invalid("Choose a supported crystal event.");

        var english = ValidateText(command.Message.EnglishText, "English", eventKey);
        var arabic = ValidateText(command.Message.ArabicText, "Arabic", eventKey);
        CrystalMessage message;
        if (command.Id is long id)
        {
            message = await messages.AsQueryable().SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
                ?? throw new GenericException(ErrorCode.Failure, ErrorMessage.NotFound, HttpStatusCode.NotFound);
        }
        else
        {
            message = new CrystalMessage();
            await messages.AddAsync(message);
        }

        message.EventKey = eventKey;
        message.EnglishText = english;
        message.ArabicText = arabic;
        await messages.SaveChangesAsync();
        return new CrystalMessageDto(message.Id, message.EventKey, message.EnglishText, message.ArabicText);
    }

    private static string ValidateText(string? value, string language, string eventKey)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 500)
            throw Invalid($"{language} text must contain between 1 and 500 characters.");
        if (text.Any(character => (char.IsControl(character) && character is not ('\n' or '\r' or '\t'))
            || character is '<' or '>'))
            throw Invalid($"{language} text must be plain text.");

        var placeholders = Regex.Matches(text, @"\{[^{}]*\}").Select(match => match.Value);
        var literalText = Regex.Replace(text, @"\{[^{}]*\}", string.Empty);
        if (literalText.Contains('{') || literalText.Contains('}') || placeholders.Any(placeholder => !IsAllowed(eventKey, placeholder)))
            throw Invalid($"{language} text contains a placeholder unavailable for this event.");
        return text;
    }

    private static bool IsAllowed(string eventKey, string placeholder) => eventKey switch
    {
        "SkipUsed" => placeholder is "{actor}" or "{target}",
        "Overtook" => placeholder == "{rank}",
        "MissionCompletedText" => placeholder == "{title}",
        "PowerUpOnYouText" => placeholder is "{actor}" or "{powerup}",
        "PowerUpOnOtherText" => placeholder is "{actor}" or "{powerup}" or "{target}",
        "FinishLineText" => placeholder == "{name}",
        _ => false
    };

    private static GenericException Invalid(string message) =>
        new(ErrorCode.ValidationError, message, HttpStatusCode.BadRequest);
}
