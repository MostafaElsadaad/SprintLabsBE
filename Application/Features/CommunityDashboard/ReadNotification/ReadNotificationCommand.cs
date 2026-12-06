using MediatR;
namespace Application.Features.CommunityDashboard.ReadNotification;
public class ReadNotificationCommand : IRequest<bool>
{
    public long UserId { get; set; }
    public long NotificationId { get; set; }
}
