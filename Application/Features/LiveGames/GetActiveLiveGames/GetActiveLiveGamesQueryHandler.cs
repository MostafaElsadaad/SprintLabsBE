using Application.Features.LiveGames.Common;
using Domain.Enums;
using Domain.Models;
using Domain.Repositories;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Responses.LiveGames;

namespace Application.Features.LiveGames.GetActiveLiveGames;

public class GetActiveLiveGamesQueryHandler(IBaseRepository<LiveGame> liveGames, ILiveGameStateStore state, IBaseRepository<StudentLicense> licenses)
    : IRequestHandler<GetActiveLiveGamesQuery, List<ActiveLiveGameResponse>>
{
    public async Task<List<ActiveLiveGameResponse>> Handle(GetActiveLiveGamesQuery request, CancellationToken cancellationToken)
    {
        state.MarkGameServerSeen();
        DateTime endedAfter = DateTime.UtcNow - LiveGameRules.EndedGameServerWindow;
        var games = await liveGames.AsQueryable().AsNoTracking().Include(g => g.Class)
            .Where(g => g.ClassId == null || (g.Class!.Status == ClassStatus.Active && g.Class.Community.Status == CommunityStatus.Active))
            .Where(g => g.Status == LiveGameStatus.Lobby || g.Status == LiveGameStatus.Running ||
                        (g.EndedAt != null && g.EndedAt >= endedAfter))
            .OrderBy(g => g.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
        var classIds = games.Where(g => g.ClassId.HasValue).Select(g => g.ClassId!.Value).ToList();
        var roster = await licenses.AsQueryable().AsNoTracking().Where(x => classIds.Contains(x.ClassId) &&
            x.Status == StudentLicenseStatus.Active && x.PlayerProfileId.HasValue).Select(x => new { x.ClassId, x.PlayerProfileId }).ToListAsync(cancellationToken);
        return games.Select(g => new ActiveLiveGameResponse
        {
            CommunityId = g.Class?.CommunityId,
            AllowedPlayerIds = g.ClassId.HasValue ? roster.Where(x => x.ClassId == g.ClassId).Select(x => x.PlayerProfileId!.Value).Distinct().ToList() : null,
            Code = g.Code,
            Status = g.Status.ToString(),
            MaxPlayers = g.MaxPlayers,
            BotCount = g.BotCount
        }).ToList();
    }
}
