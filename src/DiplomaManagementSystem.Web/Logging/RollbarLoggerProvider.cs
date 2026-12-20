namespace DiplomaManagementSystem.Web.Logging;

public sealed class RollbarLoggerProvider(IRollbarTransport transport) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new RollbarLogger(transport, categoryName);

    public void Dispose()
    {
    }

    private sealed class RollbarLogger(IRollbarTransport transport, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) =>
            logLevel is LogLevel.Error or LogLevel.Critical
            && !category.StartsWith("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", StringComparison.Ordinal)
            && !category.StartsWith("Microsoft.AspNetCore.Diagnostics.DeveloperExceptionPageMiddleware", StringComparison.Ordinal)
            && !category.StartsWith("System.Net.Http.HttpClient", StringComparison.Ordinal);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                string? template = state is IEnumerable<KeyValuePair<string, object?>> values
                    ? values.FirstOrDefault(pair => pair.Key == "{OriginalFormat}").Value as string
                    : null;
                transport.Send(RollbarReport.Create(
                    logLevel == LogLevel.Critical ? "critical" : "error", category, exception) with
                {
                    EventTemplate = template,
                });
            }
        }
    }
}
