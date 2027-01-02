using Jordnaer.Shared.Notifications;

namespace Jordnaer.Features.Notifications;

public interface INotificationHub
{
	Task ReceiveNotification(NotificationDto notification);
	Task NotificationRead(Guid notificationId);
	Task NotificationsCleared(string sourceType, string? sourceId);
	Task NotificationsDeleted(List<Guid> notificationIds);
	Task UnreadCountChanged(int totalUnread);
}
