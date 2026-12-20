using DiplomaManagementSystem.Web.Logging;

namespace DiplomaManagementSystem.Web.Tests.Logging;

public sealed class RollbarGlobalExceptionObserverTests
{
    [Fact]
    public async Task StartStop_RepeatedCalls_AreSafe()
    {
        RecordingTransport transport = new();
        using RollbarGlobalExceptionObserver observer = new(transport);

        await observer.StartAsync(CancellationToken.None);
        await observer.StartAsync(CancellationToken.None);
        await observer.StopAsync(CancellationToken.None);
        await observer.StopAsync(CancellationToken.None);

        Assert.Empty(transport.Reports);
    }

    [Fact]
    public void OnUnhandledException_Exception_ForwardsCriticalWithoutMessage()
    {
        RecordingTransport transport = new();
        using RollbarGlobalExceptionObserver observer = new(transport);

        observer.OnUnhandledException(this, new UnhandledExceptionEventArgs(
            new InvalidOperationException("private-message"), true));

        RollbarReport report = Assert.Single(transport.Reports);
        Assert.Equal("critical", report.Level);
        Assert.Equal(typeof(InvalidOperationException).FullName, report.ExceptionType);
        Assert.DoesNotContain("private-message", System.Text.Json.JsonSerializer.Serialize(report));
    }

    [Fact]
    public void OnUnhandledException_NonException_DoesNotForward()
    {
        RecordingTransport transport = new();
        using RollbarGlobalExceptionObserver observer = new(transport);

        observer.OnUnhandledException(this, new UnhandledExceptionEventArgs("private-message", false));

        Assert.Empty(transport.Reports);
    }

    [Fact]
    public void OnUnobservedTaskException_ForwardsCriticalWithoutMessage()
    {
        RecordingTransport transport = new();
        using RollbarGlobalExceptionObserver observer = new(transport);
        UnobservedTaskExceptionEventArgs args = new(new AggregateException(new IOException("private-message")));

        observer.OnUnobservedTaskException(null, args);

        RollbarReport report = Assert.Single(transport.Reports);
        Assert.Equal("critical", report.Level);
        Assert.Equal(nameof(TaskScheduler.UnobservedTaskException), report.Category);
        Assert.DoesNotContain("private-message", System.Text.Json.JsonSerializer.Serialize(report));
    }

    private sealed class RecordingTransport : IRollbarTransport
    {
        public List<RollbarReport> Reports { get; } = [];

        public void Send(RollbarReport report) => Reports.Add(report);
    }
}
