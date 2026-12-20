using System.Threading.Channels;

namespace DiplomaManagementSystem.Web.Logging;

internal sealed class RollbarWorker(
    IServiceProvider services,
    string? token,
    string environment) : BackgroundService, IRollbarTransport, IRollbarDeliveryStatistics
{
    private readonly Channel<RollbarReport> queue = Channel.CreateBounded<RollbarReport>(
        new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.Wait });

    private long dropped;
    private long failed;
    private long lastDiagnostic;

    public long Dropped => Interlocked.Read(ref dropped);
    public long Failed => Interlocked.Read(ref failed);

    public void Send(RollbarReport report)
    {
        if (!string.IsNullOrWhiteSpace(token) && !queue.Writer.TryWrite(report))
        {
            Interlocked.Increment(ref dropped);
            WriteDiagnostic("queue full");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (RollbarReport report in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using HttpClient client = services.GetRequiredService<IHttpClientFactory>().CreateClient("Rollbar");
                using HttpRequestMessage request = new(HttpMethod.Post, "api/1/item/");
                request.Headers.Add("X-Rollbar-Access-Token", token);
                request.Content = JsonContent.Create(new
                {
                    data = new
                    {
                        environment,
                        level = report.Level,
                        body = new
                        {
                            message = new
                            {
                                body = $"{report.Category}: {report.ExceptionType}\n{report.EventTemplate}\n{report.StackTrace}",
                            },
                        },
                    },
                });
                using HttpResponseMessage response = await client.SendAsync(request, stoppingToken);
                if (!response.IsSuccessStatusCode)
                {
                    Interlocked.Increment(ref failed);
                    WriteDiagnostic($"HTTP {(int)response.StatusCode}");
                }
            }
            catch (HttpRequestException exception)
            {
                Interlocked.Increment(ref failed);
                WriteDiagnostic(exception.GetType().Name);
            }
            catch (OperationCanceledException exception) when (!stoppingToken.IsCancellationRequested)
            {
                Interlocked.Increment(ref failed);
                WriteDiagnostic(exception.GetType().Name);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Interlocked.Increment(ref failed);
                WriteDiagnostic(exception.GetType().Name);
            }
        }
    }

    private void WriteDiagnostic(string reason)
    {
        long now = DateTime.UtcNow.Ticks;
        long previous = Interlocked.Read(ref lastDiagnostic);
        if (now - previous >= TimeSpan.TicksPerMinute
            && Interlocked.CompareExchange(ref lastDiagnostic, now, previous) == previous)
        {
            Console.Error.WriteLine($"Rollbar delivery failure ({reason}); failed={Failed}, dropped={Dropped}.");
        }
    }
}
