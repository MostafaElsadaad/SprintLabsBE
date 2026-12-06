using Application.Features.CommunityDashboard.Common;
using Domain.Models;
using Domain.Services;
using Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.LiveGames.Common;

public class LiveGameAuthorization(IUserService users, DashboardAuthorization dashboard, IBaseRepository<Class> classes)
{
    public async Task<DashboardScope?> ResolveAsync(long userId, CancellationToken ct)
    {
        var user = await users.GetCurrentUser(userId);
        if (user == null || user.IsSuspended || user.IsLockedOut) throw DashboardAuthorization.Forbidden();
        if (user.IsPlatformAdmin && user.Status != "Active") throw DashboardAuthorization.Forbidden();
        return user.IsPlatformAdmin ? null : await dashboard.ResolveAsync(userId, false, ct);
    }

    public async Task EnsureHostAsync(long userId, CancellationToken ct) => await ResolveAsync(userId, ct);

    public async Task<IQueryable<LiveGame>> VisibleAsync(long userId, IQueryable<LiveGame> query, CancellationToken ct)
    {
        var scope = await ResolveAsync(userId, ct);
        return scope == null ? query : query.Where(x => x.ClassId.HasValue && scope.ClassIds.Contains(x.ClassId.Value));
    }

    public async Task ValidateClassAsync(long userId, long? classId, int grade, CancellationToken ct)
    {
        var scope = await ResolveAsync(userId, ct);
        if (scope == null && !classId.HasValue) return;
        if (!classId.HasValue || classId <= 0) throw DashboardAuthorization.Invalid();
        if (scope != null) DashboardAuthorization.RequireClass(scope, classId.Value);
        var row = await classes.AsQueryable().Include(x => x.Grade).SingleOrDefaultAsync(x => x.Id == classId && x.Status == Domain.Enums.ClassStatus.Active, ct);
        if (row == null) throw DashboardAuthorization.NotFound();
        if (row.Grade.Value != grade) throw DashboardAuthorization.Invalid();
    }
}
