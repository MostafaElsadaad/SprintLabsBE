using System.Net;
using Application.Features.Admin.Communities.Common;
using Application.Features.LiveGames.Common;
using Domain.Models;
using Domain.Repositories;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Exceptions;
using Shared.Responses.LiveGames;

namespace Application.Features.LiveGames.GetLiveGame;

public class GetLiveGameQueryHandler(Application.Features.LiveGames.Common.LiveGameAuthorization access, IBaseRepository<LiveGame> liveGames, ILiveGameStateStore state)
    : IRequestHandler<GetLiveGameQuery, LiveGameResponse>
{
    public async Task<LiveGameResponse> Handle(GetLiveGameQuery request, CancellationToken cancellationToken)
    {
        await access.EnsureHostAsync(request.AuthenticatedUserId, cancellationToken);
        var game = await (await access.VisibleAsync(request.AuthenticatedUserId, liveGames.AsQueryable(), cancellationToken)).AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == request.LiveGameId, cancellationToken)
            ?? throw new GenericException(ErrorCode.Failure, ErrorMessage.NotFound, HttpStatusCode.NotFound);
        return LiveGameMapper.Map(game, state);
    }
}
