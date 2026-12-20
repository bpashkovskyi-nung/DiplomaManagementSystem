namespace DiplomaManagementSystem.Web.Logging;

public sealed class RollbarGlobalExceptionObserver(IRollbarTransport transport) : IHostedService, IDisposable
{
    private int subscribed;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref subscribed, 1) == 0)
        {
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref subscribed, 0) == 1)
        {
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        }
    }

    internal void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
    {
        if (args.ExceptionObject is Exception exception)
        {
            Report(exception, nameof(AppDomain.UnhandledException));
        }
    }

    internal void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args) =>
        Report(args.Exception, nameof(TaskScheduler.UnobservedTaskException));

    private void Report(Exception exception, string category)
    {
        transport.Send(RollbarReport.Create("critical", category, exception));
    }
}
