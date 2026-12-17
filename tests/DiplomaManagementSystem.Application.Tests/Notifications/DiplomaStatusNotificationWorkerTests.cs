using System.Runtime.CompilerServices;

using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Options;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class DiplomaStatusNotificationWorkerTests
{
    [Fact]
    public async Task ExecuteAsync_PublisherAvailable_ProcessesEachNotification()
    {
        int created = 0;
        ServiceCollection services = new();
        services.AddScoped(_ =>
        {
            created++;
            return new DiplomaStatusNotificationPublisher(
                null!, null!, null!, Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = false }),
                Microsoft.Extensions.Options.Options.Create(new BootstrapOptions()), NullLogger<DiplomaStatusNotificationPublisher>.Instance);
        });
        using ServiceProvider provider = services.BuildServiceProvider();
        using DiplomaStatusNotificationWorker worker = new(
            new FiniteQueue(2), provider.GetRequiredService<IServiceScopeFactory>(),
            new FixedOptionsMonitor(new MailOptions()), new RecordingLogger());

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;

        Assert.Equal(2, created);
    }

    [Fact]
    public async Task ExecuteAsync_PublisherMissing_LogsFailureAndContinues()
    {
        using ServiceProvider provider = new ServiceCollection().BuildServiceProvider();
        RecordingLogger logger = new();
        using DiplomaStatusNotificationWorker worker = new(
            new FiniteQueue(2), provider.GetRequiredService<IServiceScopeFactory>(),
            new FixedOptionsMonitor(new MailOptions { MaxRetryAttempts = 1 }), logger);

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;

        Assert.Equal(2, logger.Errors);
    }

    private sealed class FiniteQueue(int count) : IDiplomaStatusNotificationQueue
    {
        public bool TryEnqueue(DiplomaStatusNotification notification) => false;

        public async IAsyncEnumerable<DiplomaStatusNotification> ReadAllAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            for (int index = 0; index < count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return new DiplomaStatusNotification(
                    DiplomaStatusNotificationKind.TopicSubmitted, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            }
        }
    }

    private sealed class FixedOptionsMonitor(MailOptions options) : IOptionsMonitor<MailOptions>
    {
        public MailOptions CurrentValue => options;

        public MailOptions Get(string? name) => options;

        public IDisposable? OnChange(Action<MailOptions, string?> listener) => null;
    }

    private sealed class RecordingLogger : ILogger<DiplomaStatusNotificationWorker>
    {
        public int Errors { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                Errors++;
            }
        }
    }
}

public sealed class DiplomaStatusNotificationRetryPolicyTests
{
    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(20, 30)]
    public void GetDelay_UsesExponentialBackoffWithCap(int attempt, int expectedSeconds)
    {
        MailOptions options = new() { InitialRetryDelaySeconds = 5, MaxRetryDelaySeconds = 30 };

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), DiplomaStatusNotificationRetryPolicy.GetDelay(options, attempt));
    }

    [Fact]
    public void GetDelay_InvalidConfiguration_UsesAtLeastOneSecond()
    {
        MailOptions options = new() { InitialRetryDelaySeconds = 0, MaxRetryDelaySeconds = -1 };

        Assert.Equal(TimeSpan.FromSeconds(1), DiplomaStatusNotificationRetryPolicy.GetDelay(options, 10));
    }
}
