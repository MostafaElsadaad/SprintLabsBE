using System.Net;
using Application.Features.CrystalMessages.Common;
using Domain.Models;
using Domain.Repositories;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Exceptions;

namespace Application.Features.CrystalMessages.DeleteCrystalMessage;

public sealed class DeleteCrystalMessageCommandHandler(IBaseRepository<CrystalMessage> messages, IUserService users)
    : IRequestHandler<DeleteCrystalMessageCommand>
{
    public async Task Handle(DeleteCrystalMessageCommand command, CancellationToken cancellationToken)
    {
        await CrystalMessageAuthorization.RequirePlatformAdmin(users, command.UserId);
        var message = await messages.AsQueryable().SingleOrDefaultAsync(row => row.Id == command.Id, cancellationToken)
            ?? throw new GenericException(ErrorCode.Failure, ErrorMessage.NotFound, HttpStatusCode.NotFound);
        await messages.DeleteAsync(message);
        await messages.SaveChangesAsync();
    }
}
