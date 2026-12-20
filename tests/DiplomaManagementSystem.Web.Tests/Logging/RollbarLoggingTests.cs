using DiplomaManagementSystem.Web.Logging;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DiplomaManagementSystem.Web.Tests.Logging;

public sealed class RollbarLoggingTests
{
    [Theory]
    [InlineData(LogLevel.Trace, 0)]
    [InlineData(LogLevel.Debug, 0)]
    [InlineData(LogLevel.Information, 0)]
    [InlineData(LogLevel.Warning, 0)]
    [InlineData(LogLevel.Error, 1)]
    [InlineData(LogLevel.Critical, 1)]
    public void Log_Levels_OnlySendsErrors(LogLevel level, int count)
    {
        RecordingTransport transport = new();
        using RollbarLoggerProvider provider = new(transport);
        ILogger logger = provider.CreateLogger("BackgroundWorker");

        logger.Log(level, new InvalidOperationException("secret-password"), "Sensitive {Token}", "secret-token");

        Assert.Equal(count, transport.Reports.Count);
        if (count > 0)
        {
            string report = System.Text.Json.JsonSerializer.Serialize(transport.Reports[0]);
            Assert.DoesNotContain("secret-password", report);
            Assert.DoesNotContain("secret-token", report);
            Assert.Contains("BackgroundWorker", report);
        }
    }

    [Fact]
    public async Task InvokeAsync_UnhandledException_SendsOnceAndRethrows()
    {
        RecordingTransport transport = new();
        DefaultHttpContext context = new();
        using MemoryStream response = new();
        context.Response.Body = response;
        RollbarExceptionMiddleware middleware = new(_ => throw new InvalidOperationException("secret-password"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context, transport));

        Assert.Single(transport.Reports);
        Assert.DoesNotContain("secret-password", System.Text.Json.JsonSerializer.Serialize(transport.Reports[0]));
    }

    [Fact]
    public async Task InvokeAsync_Success_DoesNotSend()
    {
        RecordingTransport transport = new();
        DefaultHttpContext context = new();
        RollbarExceptionMiddleware middleware = new(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context, transport);

        Assert.Empty(transport.Reports);
    }

    [Fact]
    public async Task Send_WithoutToken_DoesNotCreateHttpClient()
    {
        ServiceCollection services = new();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment());
        services.AddLogging();
        services.AddRollbarLogging(new ConfigurationBuilder().Build());
        RecordingClientFactory factory = new();
        services.AddSingleton<IHttpClientFactory>(factory);
        using ServiceProvider provider = services.BuildServiceProvider();
        IHostedService worker = Assert.IsAssignableFrom<IHostedService>(provider.GetRequiredService<IRollbarTransport>());
        await worker.StartAsync(CancellationToken.None);
        provider.GetRequiredService<IRollbarTransport>().Send(new("error", "Worker", "Exception", null));
        await worker.StopAsync(CancellationToken.None);
        Assert.Equal(0, factory.Calls);
    }

    private sealed class RecordingClientFactory : IHttpClientFactory
    {
        public int Calls { get; private set; }

        public HttpClient CreateClient(string name)
        {
            Calls++;
            throw new InvalidOperationException("Unexpected HTTP client");
        }
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
    [Fact]
    public async Task InvokeAsync_RequestCancelled_DoesNotSend()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        DefaultHttpContext context = new() { RequestAborted = cancellation.Token };
        RecordingTransport transport = new();
        RollbarExceptionMiddleware middleware = new(_ => Task.FromCanceled(cancellation.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => middleware.InvokeAsync(context, transport));

        Assert.Empty(transport.Reports);
    }

    [Fact]
    public void Log_StructuredValues_PreservesTemplateWithoutValues()
    {
        RecordingTransport transport = new();
        using RollbarLoggerProvider provider = new(transport);
        ILogger logger = provider.CreateLogger("Worker");

        logger.LogError("Failure for {User}", "private-value");

        RollbarReport report = Assert.Single(transport.Reports);
        Assert.Equal("Failure for {User}", report.EventTemplate);
        Assert.DoesNotContain("private-value", System.Text.Json.JsonSerializer.Serialize(report));
    }

    [Theory]
    [InlineData(200, 0)]
    [InlineData(401, 1)]
    [InlineData(0, 1)]
    public async Task Send_WithTransportOutcome_UsesExpectedRequestAndTracksFailure(int status, int failures)
    {
        RecordingHandler handler = new(status);
        ServiceCollection services = new();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment());
        services.AddLogging();
        services.AddRollbarLogging(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Rollbar:AccessToken"] = "fake-test-token" }).Build());
        services.AddSingleton<IHttpClientFactory>(new FakeClientFactory(handler));
        using ServiceProvider provider = services.BuildServiceProvider();
        IHostedService worker = Assert.IsAssignableFrom<IHostedService>(provider.GetRequiredService<IRollbarTransport>());
        IRollbarDeliveryStatistics statistics = provider.GetRequiredService<IRollbarDeliveryStatistics>();
        await worker.StartAsync(CancellationToken.None);
        try
        {
            ILogger logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Worker");
            logger.LogError(new InvalidOperationException("private-exception"), "Failure for {User}", "private-value");
            using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
            var request = await handler.Request.Task.WaitAsync(deadline.Token);
            Assert.Equal("https://example.invalid/api/1/item/", request.Uri);
            Assert.Equal("fake-test-token", request.Token);
            Assert.Contains("Failure for {User}", request.Body);
            Assert.DoesNotContain("private-value", request.Body);
            Assert.DoesNotContain("private-exception", request.Body);
            if (failures > 0)
            {
                while (statistics.Failed < failures)
                {
                    deadline.Token.ThrowIfCancellationRequested();
                    await Task.Yield();
                }
            }

            Assert.Equal(failures, statistics.Failed);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Send_UnexpectedTransportFailure_ContinuesProcessing()
    {
        using RecoveringHandler handler = new();
        ServiceCollection services = new();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment());
        services.AddLogging();
        services.AddRollbarLogging(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Rollbar:AccessToken"] = "fake-test-token" }).Build());
        services.AddSingleton<IHttpClientFactory>(new RecoveringClientFactory(handler));
        using ServiceProvider provider = services.BuildServiceProvider();
        IRollbarTransport transport = provider.GetRequiredService<IRollbarTransport>();
        IHostedService worker = Assert.IsAssignableFrom<IHostedService>(transport);
        IRollbarDeliveryStatistics statistics = provider.GetRequiredService<IRollbarDeliveryStatistics>();
        await worker.StartAsync(CancellationToken.None);
        try
        {
            transport.Send(new("error", "Worker", "Exception", null));
            transport.Send(new("error", "Worker", "Exception", null));
            using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(10));
            await handler.SecondRequest.Task.WaitAsync(deadline.Token);
            Assert.Equal(1, statistics.Failed);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private sealed class RecoveringClientFactory(RecoveringHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false) { BaseAddress = new Uri("https://example.invalid/") };
    }

    private sealed class RecoveringHandler : HttpMessageHandler
    {
        private int calls;

        public TaskCompletionSource SecondRequest { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                throw new InvalidOperationException("Simulated unexpected transport failure");
            }

            SecondRequest.TrySetResult();
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
        }
    }
    private sealed class FakeClientFactory(RecordingHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("Rollbar", name);
            return new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("https://example.invalid/") };
        }
    }

    private sealed class RecordingHandler(int status) : HttpMessageHandler
    {
        public TaskCompletionSource<(string Uri, string Token, string Body)> Request { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Request.TrySetResult((request.RequestUri!.AbsoluteUri,
                request.Headers.GetValues("X-Rollbar-Access-Token").Single(), body));
            if (status == 0)
            {
                throw new TaskCanceledException("Simulated timeout");
            }

            return new HttpResponseMessage((System.Net.HttpStatusCode)status);
        }
    }
    private sealed class RecordingTransport : IRollbarTransport
    {
        public List<RollbarReport> Reports { get; } = [];

        public void Send(RollbarReport report) => Reports.Add(report);
    }
}
