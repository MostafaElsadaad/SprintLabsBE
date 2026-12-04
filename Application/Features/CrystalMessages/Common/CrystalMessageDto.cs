namespace Application.Features.CrystalMessages.Common;

public sealed record CrystalMessageDto(long Id, string EventKey, string EnglishText, string ArabicText);
