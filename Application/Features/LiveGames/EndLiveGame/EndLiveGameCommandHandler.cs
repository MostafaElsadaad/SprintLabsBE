using System.Net;
using Application.Features.Admin.Communities.Common;
using Application.Features.LiveGames.Common;
using Domain.Enums;
using Domain.Models;
using Domain.Repositories;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Enums;
using Shared.Exceptions;
using Shared.Responses.LiveGames;

namespace Application.Features.LiveGames.EndLiveGame;

/// <summary>
/// Ends a game from the dashboard. A lobby is cancelled; a running game is completed and the game
/// server ends the match on its next poll, then reports the final standings.
/// </summary>
public class EndLiveGameCommandHandler(
    Application.Features.LiveGames.Common.LiveGameAuthorization access,
    IBaseRepository<LiveGame> liveGames,
    ILiveGameStateStore state,
    ILiveGameBroadcaster broadcaster)
    : IRequestHandler<EndLiveGameCommand, LiveGameResponse>
{
    public async Task<LiveGameResponse> Handle(EndLiveGameCommand request, CancellationToken cancellationToken)
    {
        await access.EnsureHostAsync(request.AuthenticatedUserId, cancellationToken);
        var game = await (await access.VisibleAsync(request.AuthenticatedUserId, liveGames.AsQueryable(), cancellationToken))
            .FirstOrDefaultAsync(g => g.Id == request.LiveGameId, cancellationToken)
            ?? throw new GenericException(ErrorCode.Failure, ErrorMessage.NotFound, HttpStatusCode.NotFound);

        if (game.Status is LiveGameStatus.Lobby or LiveGameStatus.Running)
        {
            game.Status = game.Status == LiveGameStatus.Lobby ? LiveGameStatus.Cancelled : LiveGameStatus.Completed;
            game.EndedAt = DateTime.UtcNow;
            var standings = state.Standings(game.Id);
            var rounds = state.Rounds(game.Id);
            if (standings.Count > 0 || rounds.Count > 0) game.ResultJson = LiveGameMapper.SerializeResults(standings, rounds);
            await liveGames.SaveChangesAsync();
        }

        var snapshot = LiveGameMapper.Map(game, state);
        await broadcaster.PublishAsync(snapshot, cancellationToken);
        return snapshot;
    }
}
