using System.Threading.Channels;

namespace DiplomaManagementSystem.Application.Notifications;

internal interface IDiplomaStatusNotificationQueue
{
    bool TryEnqueue(DiplomaStatusNotification notification);

    IAsyncEnumerable<DiplomaStatusNotification> ReadAllAsync(CancellationToken cancellationToken);
}

internal sealed class DiplomaStatusNotificationQueue : IDiplomaStatusNotificationQueue
{
    private readonly Channel<DiplomaStatusNotification> _channel =
        Channel.CreateUnbounded<DiplomaStatusNotification>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                AllowSynchronousContinuations = false,
            });

    public bool TryEnqueue(DiplomaStatusNotification notification) =>
        _channel.Writer.TryWrite(notification);

    public IAsyncEnumerable<DiplomaStatusNotification> ReadAllAsync(
        CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
