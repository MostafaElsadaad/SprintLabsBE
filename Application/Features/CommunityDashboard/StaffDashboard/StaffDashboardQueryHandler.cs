using Domain.Enums;
using Domain.Models;
using Domain.Repositories;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Responses;
using Application.Features.CommunityDashboard.Common;

namespace Application.Features.CommunityDashboard.StaffDashboard;

public class StaffDashboardQueryHandler : IRequestHandler<StaffDashboardQuery, StaffDashboardResponse>
{
    private readonly DashboardAuthorization _authorization;
    private readonly DashboardProjection _projection;
    private readonly IBaseRepository<TeacherInvitation> _invitations;
    private readonly IBaseRepository<StudentLicense> _licenses;
    private readonly DashboardGameplay _gameplay;
    private readonly IBaseRepository<LiveGame> _liveGames;

    public StaffDashboardQueryHandler(DashboardAuthorization authorization, DashboardProjection projection, IBaseRepository<TeacherInvitation> invitations, IBaseRepository<StudentLicense> licenses, DashboardGameplay gameplay, IBaseRepository<LiveGame> liveGames)
    {
        _authorization = authorization;
        _projection = projection;
        _invitations = invitations;
        _licenses = licenses;
        _gameplay = gameplay;
        _liveGames = liveGames;
    }

    public async Task<StaffDashboardResponse> Handle(StaffDashboardQuery request, CancellationToken ct)
    {
        var scope = await _authorization.ResolveAsync(request.UserId, false, ct);
        var period = DashboardPeriod.Range(request.From, request.To);
        var classes = (await _projection.ClassesAsync(scope, ct)).Where(x => x.Status != "ARCHIVED").ToList();
        var classIds = classes.Select(x => x.Id).ToList();
        var upcoming = await _liveGames.AsQueryable().Where(x => x.ClassId.HasValue && classIds.Contains(x.ClassId.Value) &&
            x.Status == LiveGameStatus.Lobby && x.ScheduledAt >= DateTime.UtcNow).GroupBy(x => x.ClassId!.Value)
            .Select(g => new {Id = g.Key, At = g.Min(x => x.ScheduledAt)}).ToDictionaryAsync(x => x.Id, x => x.At, ct);
        foreach (var row in classes) row.NextSession = upcoming.GetValueOrDefault(row.Id);
        var week = DashboardPeriod.WeekStart(DateTime.UtcNow);
        var licenses = _licenses.AsQueryable().Where(x => x.CommunityId == scope.CommunityId &&
            classIds.Contains(x.ClassId) && x.Status != StudentLicenseStatus.Revoked);
        var activity = await _gameplay.ReadAsync(scope, period.From, period.ToExclusive, ct);
        var previous = await _gameplay.ReadAsync(scope, period.From - (period.ToExclusive - period.From), period.From, ct);
        var weekly = await _gameplay.ReadAsync(scope, week, week.AddDays(7), ct);
        var previousWeek = await _gameplay.ReadAsync(scope, week.AddDays(-7), week, ct);
        var studentCount = await licenses.CountAsync(ct);
        var hours = DashboardGameplay.Hours(activity);
        var weeklyHours = DashboardGameplay.Hours(weekly);
        return new StaffDashboardResponse
        {
            GameplayMetricsAvailable = true,
            GameplayHours = hours, GameplayHoursThisWeek = weeklyHours,
            GameplayHoursChangeVsPreviousMonthPercent = DashboardGameplay.Change(hours, DashboardGameplay.Hours(previous)),
            SessionsThisWeek = weekly.Count,
            SessionsChangeVsLastWeekPercent = DashboardGameplay.Change(weekly.Count, previousWeek.Count),
            AvgHoursPerStudent = studentCount == 0 ? 0 : Math.Round(weeklyHours / studentCount, 4),
            Role = scope.IsOwner ? "COMMUNITY_ADMIN" : "TEACHER",
            Classes = classes, ActiveClasses = classes.Count, TotalStudents = await licenses.CountAsync(ct),
            NewStudentsThisWeek = await licenses.CountAsync(x => x.CreatedAt >= week && x.CreatedAt < week.AddDays(7), ct),
            GradesCount = scope.IsOwner ? 6 : classes.Select(x => x.Grade.Id).Distinct().Count(),
            TeachersCount = scope.IsOwner ? (await _projection.TeachersAsync(scope, ct)).Count(x => x.Status != "INACTIVE") : null,
            PendingInvitationsCount = scope.IsOwner ? await _invitations.AsQueryable().CountAsync(x =>
                x.CommunityUser.CommunityId == scope.CommunityId && x.CommunityUser.Role == CommunityUserRole.Teacher &&
                x.CommunityUser.Status == CommunityUserStatus.Pending && x.AcceptedAt == null && x.RevokedAt == null &&
                x.ExpiresAt > DateTime.UtcNow, ct) : null
        };
    }
}
