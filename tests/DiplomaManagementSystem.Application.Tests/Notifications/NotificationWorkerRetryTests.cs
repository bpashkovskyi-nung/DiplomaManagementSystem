using System.Runtime.CompilerServices;

using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Options;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class NotificationWorkerRetryTests
{
    [Fact]
    public async Task ExecuteAsync_FirstScopeFails_RetriesWithFreshScope()
    {
        int attempts = 0;
        ServiceCollection services = new();
        services.AddScoped(_ =>
        {
            if (++attempts == 1)
            {
                throw new InvalidOperationException("temporary failure");
            }

            return new DiplomaStatusNotificationPublisher(null!, null!, null!,
                Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = false }), Microsoft.Extensions.Options.Options.Create(new BootstrapOptions()),
                NullLogger<DiplomaStatusNotificationPublisher>.Instance);
        });
        using ServiceProvider provider = services.BuildServiceProvider();
        using DiplomaStatusNotificationWorker worker = new(new SingleNotification(),
            provider.GetRequiredService<IServiceScopeFactory>(), new FixedOptions(new MailOptions
            {
                MaxRetryAttempts = 2,
                InitialRetryDelaySeconds = 1,
                MaxRetryDelaySeconds = 1,
            }), NullLogger<DiplomaStatusNotificationWorker>.Instance);

        await worker.StartAsync(TestContext.Current.CancellationToken);
        await worker.ExecuteTask!;

        Assert.Equal(2, attempts);
    }

    private sealed class SingleNotification : IDiplomaStatusNotificationQueue
    {
        public bool TryEnqueue(DiplomaStatusNotification notification) => false;

        public async IAsyncEnumerable<DiplomaStatusNotification> ReadAllAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            cancellationToken.ThrowIfCancellationRequested();
            yield return new DiplomaStatusNotification(DiplomaStatusNotificationKind.TopicSubmitted,
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        }
    }

    private sealed class FixedOptions(MailOptions options) : IOptionsMonitor<MailOptions>
    {
        public MailOptions CurrentValue => options;
        public MailOptions Get(string? name) => options;
        public IDisposable? OnChange(Action<MailOptions, string?> listener) => null;
    }
}
