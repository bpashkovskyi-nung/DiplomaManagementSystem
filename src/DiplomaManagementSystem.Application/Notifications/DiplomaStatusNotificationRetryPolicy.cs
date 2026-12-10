using DiplomaManagementSystem.Application.Options;

namespace DiplomaManagementSystem.Application.Notifications;

internal static class DiplomaStatusNotificationRetryPolicy
{
    public static TimeSpan GetDelay(MailOptions options, int failedAttempt)
    {
        int initialSeconds = Math.Max(1, options.InitialRetryDelaySeconds);
        int maxSeconds = Math.Max(initialSeconds, options.MaxRetryDelaySeconds);
        int exponent = Math.Clamp(failedAttempt - 1, 0, 30);
        double delaySeconds = initialSeconds * Math.Pow(2, exponent);

        return TimeSpan.FromSeconds(Math.Min(delaySeconds, maxSeconds));
    }
}
