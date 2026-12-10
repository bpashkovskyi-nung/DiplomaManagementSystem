namespace DiplomaManagementSystem.Application.Notifications.Contracts;

public interface IDiplomaStatusNotificationPublisher
{
    Task PublishAsync(DiplomaStatusNotification notification, CancellationToken cancellationToken = default);
}
