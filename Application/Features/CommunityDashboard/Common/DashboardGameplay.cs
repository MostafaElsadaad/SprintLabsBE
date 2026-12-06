using Domain.Enums;
using Domain.Models;
using Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.CommunityDashboard.Common;

/// <summary>Completed community activity for the caller's currently authorized roster, not app-presence telemetry.</summary>
public class DashboardGameplay(IBaseRepository<MatchPlayer> matches, IBaseRepository<StudentLicense> licenses)
{
    public IQueryable<MatchPlayer> Query(DashboardScope scope, long? classId = null)
    {
        if (classId.HasValue) DashboardAuthorization.RequireClass(scope, classId.Value);
        var roster = licenses.AsQueryable().Where(x => x.CommunityId == scope.CommunityId &&
            scope.ClassIds.Contains(x.ClassId) && (!classId.HasValue || x.ClassId == classId));
        return matches.AsQueryable().AsNoTracking().Where(x => x.CommunityId == scope.CommunityId &&
            x.Match.CommunityId == scope.CommunityId && x.Match.Status == MatchStatus.Completed &&
            roster.Any(s => s.PlayerProfileId == x.PlayerProfileId));
    }

    public Task<List<MatchPlayer>> ReadAsync(DashboardScope scope, DateTime from, DateTime to, CancellationToken ct, long? classId = null)
        => Query(scope, classId).Where(x => (x.Match.CompletedAt ?? x.Match.EndedAt) >= from &&
            (x.Match.CompletedAt ?? x.Match.EndedAt) < to).Include(x => x.Match).Include(x => x.PlayerProfile).ToListAsync(ct);

    public static decimal Hours(IEnumerable<MatchPlayer> rows) => Math.Round((decimal)rows.Sum(x =>
        Math.Max(0, ((x.Match.EndedAt ?? x.Match.CompletedAt ?? x.Match.StartedAt) - x.Match.StartedAt).TotalHours)), 4);

    public static decimal Change(decimal current, decimal previous) => previous == 0 ? 0 : Math.Round((current - previous) * 100 / previous, 2);
    public static decimal Accuracy(IEnumerable<MatchPlayer> rows)
    {
        var data = rows.ToList();
        var correct = data.Sum(x => (long)x.CorrectAnswers);
        var total = correct + data.Sum(x => (long)x.WrongAnswers);
        return total == 0 ? 0 : Math.Round(correct * 100m / total, 2);
    }
}
