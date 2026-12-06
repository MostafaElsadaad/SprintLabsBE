using Domain.Enums;
using Domain.Models;
using Domain.Repositories;
using Domain.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Responses;
using Application.Features.CommunityDashboard.Common;

namespace Application.Features.CommunityDashboard.GetDashboardClass;

public class GetDashboardClassQueryHandler : IRequestHandler<GetDashboardClassQuery, ClassDetail>
{
    private readonly DashboardAuthorization _authorization;
    private readonly DashboardProjection _projection;
    private readonly DashboardGameplay _gameplay;

    public GetDashboardClassQueryHandler(DashboardAuthorization authorization, DashboardProjection projection, DashboardGameplay gameplay)
    {
        _authorization = authorization;
        _projection = projection;
        _gameplay = gameplay;
    }

    public async Task<ClassDetail> Handle(GetDashboardClassQuery request, CancellationToken ct)
    {
        var scope = await _authorization.ResolveAsync(request.UserId, false, ct);
        DashboardAuthorization.RequireClass(scope, request.ClassId);
        var row = (await _projection.ClassesAsync(scope, ct)).Single(x => x.Id == request.ClassId);
        var activity = await _gameplay.Query(scope, request.ClassId).Include(x => x.Match).ToListAsync(ct);
        var roster = await _projection.StudentsAsync(scope, request.ClassId, ct);
        var activePlayers = activity.Where(x => (x.Match.CompletedAt ?? x.Match.EndedAt) >= DateTime.UtcNow.AddDays(-7))
            .Select(x => x.PlayerProfileId).ToHashSet();
        return new ClassDetail
        {
            GameplayMetricsAvailable = true, AvgScore = DashboardGameplay.Accuracy(activity),
            InactiveStudentsCount = roster.Count(x => x.PlayerProfileId.HasValue && !activePlayers.Contains(x.PlayerProfileId.Value)),
            LastActiveAt = activity.Select(x => x.Match.CompletedAt ?? x.Match.EndedAt).Max(),
            IsOwner = scope.IsOwner, TeacherName = scope.IsCoordinator ? string.Join(", ", row.Teachers.Select(x => x.FullName)) : row.Teachers.FirstOrDefault(x => x.Id == request.UserId)?.FullName ?? string.Empty,
            Id = row.Id, Name = row.Name, Grade = row.Grade, Teachers = row.Teachers,
            StudentsCount = row.StudentsCount, CreatedAt = row.CreatedAt, Status = row.Status,
            Term = row.Term, TermProgress = row.TermProgress,
            StudentsPreview = (await _projection.StudentsAsync(scope, request.ClassId, ct))
                .OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id).Take(4).ToList()
        };
    }
}
