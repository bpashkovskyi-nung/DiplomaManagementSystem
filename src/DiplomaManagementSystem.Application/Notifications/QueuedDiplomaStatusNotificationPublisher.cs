using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;

using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Notifications;

internal sealed class QueuedDiplomaStatusNotificationPublisher(
    IDiplomaStatusNotificationQueue queue,
    IOptions<MailOptions> mailOptions) : IDiplomaStatusNotificationPublisher
{
    public Task PublishAsync(
        DiplomaStatusNotification notification,
        CancellationToken cancellationToken = default)
    {
        if (!mailOptions.Value.Enabled)
        {
            return Task.CompletedTask;
        }

        queue.TryEnqueue(notification);
        return Task.CompletedTask;
    }
}
