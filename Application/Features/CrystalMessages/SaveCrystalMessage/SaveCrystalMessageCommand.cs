using Application.Features.CrystalMessages.Common;
using MediatR;

namespace Application.Features.CrystalMessages.SaveCrystalMessage;

public sealed record SaveCrystalMessageCommand(long UserId, long? Id, SaveCrystalMessageRequest Message)
    : IRequest<CrystalMessageDto>;
