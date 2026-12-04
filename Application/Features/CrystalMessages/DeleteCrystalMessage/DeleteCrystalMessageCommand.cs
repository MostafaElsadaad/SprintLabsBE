using MediatR;

namespace Application.Features.CrystalMessages.DeleteCrystalMessage;

public sealed record DeleteCrystalMessageCommand(long UserId, long Id) : IRequest;
