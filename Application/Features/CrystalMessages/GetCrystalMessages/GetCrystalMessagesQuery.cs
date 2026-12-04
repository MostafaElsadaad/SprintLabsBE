using Application.Features.CrystalMessages.Common;
using MediatR;

namespace Application.Features.CrystalMessages.GetCrystalMessages;

public sealed record GetCrystalMessagesQuery : IRequest<CrystalMessageDto[]>;
