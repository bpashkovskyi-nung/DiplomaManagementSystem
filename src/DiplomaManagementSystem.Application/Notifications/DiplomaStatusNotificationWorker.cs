using DiplomaManagementSystem.Application.Options;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Notifications;

internal sealed class DiplomaStatusNotificationWorker(
    IDiplomaStatusNotificationQueue queue,
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<MailOptions> mailOptions,
    ILogger<DiplomaStatusNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (DiplomaStatusNotification notification in queue.ReadAllAsync(stoppingToken))
        {
            await ProcessWithRetryAsync(notification, stoppingToken);
        }
    }

    private async Task ProcessWithRetryAsync(
        DiplomaStatusNotification notification,
        CancellationToken cancellationToken)
    {
        MailOptions options = mailOptions.CurrentValue;
        int maxAttempts = Math.Max(1, options.MaxRetryAttempts);

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                DiplomaStatusNotificationPublisher publisher =
                    scope.ServiceProvider.GetRequiredService<DiplomaStatusNotificationPublisher>();

                await publisher.PublishAsync(notification, cancellationToken);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                if (attempt == maxAttempts)
                {
                    logger.LogError(
                        exception,
                        "Notification {Kind} for diploma {DiplomaId} failed after {Attempts} attempts.",
                        notification.Kind,
                        notification.DiplomaId,
                        maxAttempts);
                    return;
                }

                TimeSpan delay = DiplomaStatusNotificationRetryPolicy.GetDelay(options, attempt);
                logger.LogWarning(
                    exception,
                    "Notification {Kind} for diploma {DiplomaId} failed on attempt {Attempt}/{MaxAttempts}; retrying in {Delay}.",
                    notification.Kind,
                    notification.DiplomaId,
                    attempt,
                    maxAttempts,
                    delay);

                await Task.Delay(delay, cancellationToken);
            }
        }
    }
}
