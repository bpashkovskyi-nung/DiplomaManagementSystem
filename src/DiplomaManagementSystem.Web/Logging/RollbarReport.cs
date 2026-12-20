using System.Diagnostics;

namespace DiplomaManagementSystem.Web.Logging;

public sealed record RollbarReport(string Level, string Category, string ExceptionType, string? StackTrace)
{
    public string? EventTemplate { get; init; }

    internal static RollbarReport Create(string level, string category, Exception? exception)
    {
        string? stack = exception is null
            ? null
            : string.Join("\n", new StackTrace(exception, fNeedFileInfo: true).GetFrames().Select(frame =>
            {
                var method = frame.GetMethod();
                int line = frame.GetFileLineNumber();
                return $"{method?.DeclaringType?.FullName}.{method?.Name}{(line > 0 ? $":{line}" : "")}";
            }));

        return new(level, category, exception?.GetType().FullName ?? "LogEvent", stack);
    }
}

public interface IRollbarTransport
{
    void Send(RollbarReport report);
}

public interface IRollbarDeliveryStatistics
{
    long Dropped { get; }
    long Failed { get; }
}
