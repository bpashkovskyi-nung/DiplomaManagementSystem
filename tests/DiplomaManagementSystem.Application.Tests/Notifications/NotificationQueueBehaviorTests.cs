using DiplomaManagementSystem.Application.Notifications;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class NotificationQueueBehaviorTests
{
    [Fact]
    public async Task ReadAllAsync_QueuedNotifications_PreservesOrderAndHonorsCancellation()
    {
        DiplomaStatusNotificationQueue queue = new();
        DiplomaStatusNotification first = new(DiplomaStatusNotificationKind.SupervisorConfirmed, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        DiplomaStatusNotification second = new(DiplomaStatusNotificationKind.SupervisorRejected, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Assert.True(queue.TryEnqueue(first));
        Assert.True(queue.TryEnqueue(second));
        using CancellationTokenSource cancellation = new();
        await using var reader = queue.ReadAllAsync(cancellation.Token).GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        Assert.Equal(first, reader.Current);
        Assert.True(await reader.MoveNextAsync());
        Assert.Equal(second, reader.Current);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await reader.MoveNextAsync());
    }
}
