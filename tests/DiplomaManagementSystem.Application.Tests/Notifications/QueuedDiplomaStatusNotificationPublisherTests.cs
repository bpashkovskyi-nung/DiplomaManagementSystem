using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Options;

using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class QueuedDiplomaStatusNotificationPublisherTests
{
    [Fact]
    public async Task PublishAsync_WhenEnabled_EnqueuesAndReturns()
    {
        FakeQueue queue = new();
        QueuedDiplomaStatusNotificationPublisher publisher = new(
            queue,
            Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = true }));

        DiplomaStatusNotification notification = new(
            DiplomaStatusNotificationKind.SupervisorRejected,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());

        await publisher.PublishAsync(notification, CancellationToken.None);

        Assert.Single(queue.Items);
        Assert.Same(notification, queue.Items[0]);
    }

    [Fact]
    public async Task PublishAsync_WhenDisabled_DoesNotEnqueue()
    {
        FakeQueue queue = new();
        QueuedDiplomaStatusNotificationPublisher publisher = new(
            queue,
            Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = false }));

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.SupervisorConfirmed,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.Empty(queue.Items);
    }

    [Fact]
    public void RetryPolicy_UsesExponentialBackoffAndCapsDelay()
    {
        MailOptions options = new()
        {
            InitialRetryDelaySeconds = 2,
            MaxRetryDelaySeconds = 7,
        };

        Assert.Equal(TimeSpan.FromSeconds(2), DiplomaStatusNotificationRetryPolicy.GetDelay(options, 1));
        Assert.Equal(TimeSpan.FromSeconds(4), DiplomaStatusNotificationRetryPolicy.GetDelay(options, 2));
        Assert.Equal(TimeSpan.FromSeconds(7), DiplomaStatusNotificationRetryPolicy.GetDelay(options, 3));
        Assert.Equal(TimeSpan.FromSeconds(7), DiplomaStatusNotificationRetryPolicy.GetDelay(options, 8));
    }

    private sealed class FakeQueue : IDiplomaStatusNotificationQueue
    {
        public List<DiplomaStatusNotification> Items { get; } = [];

        public bool TryEnqueue(DiplomaStatusNotification notification)
        {
            Items.Add(notification);
            return true;
        }

        public async IAsyncEnumerable<DiplomaStatusNotification> ReadAllAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            foreach (DiplomaStatusNotification item in Items)
            {
                yield return item;
            }
        }
    }
}
