using Application.Features.CommunityDashboard.Common;
using Domain.Models;
using Domain.Repositories;
using MediatR;
using Microsoft.EntityFrameworkCore;
namespace Application.Features.CommunityDashboard.ReadNotification;
public class ReadNotificationCommandHandler(DashboardAuthorization authorization, IBaseRepository<Notification> notifications)
    : IRequestHandler<ReadNotificationCommand, bool>
{
    public async Task<bool> Handle(ReadNotificationCommand request, CancellationToken ct)
    {
        var scope = await authorization.ResolveAsync(request.UserId, false, ct);
        var row = await notifications.AsQueryable().SingleOrDefaultAsync(x => x.Id == request.NotificationId &&
            x.RecipientUserId == request.UserId && x.CommunityId == scope.CommunityId, ct)
            ?? throw DashboardAuthorization.NotFound();
        if (!row.IsRead) {row.IsRead = true; await notifications.SaveChangesAsync();}
        return true;
    }
}
