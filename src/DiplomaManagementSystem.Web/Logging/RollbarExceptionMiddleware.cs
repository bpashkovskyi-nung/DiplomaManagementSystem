namespace DiplomaManagementSystem.Web.Logging;

public sealed class RollbarExceptionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IRollbarTransport transport)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (
            !(exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested))
        {
            transport.Send(RollbarReport.Create("error", nameof(RollbarExceptionMiddleware), exception));
            throw;
        }
    }
}
