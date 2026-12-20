namespace DiplomaManagementSystem.Web.Logging;

public static class RollbarLoggingExtensions
{
    public static IServiceCollection AddRollbarLogging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient("Rollbar", client =>
        {
            client.BaseAddress = new Uri("https://api.rollbar.com/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddSingleton(provider => new RollbarWorker(
            provider,
            configuration["Rollbar:AccessToken"],
            provider.GetRequiredService<IHostEnvironment>().EnvironmentName));
        services.AddSingleton<IRollbarTransport>(provider => provider.GetRequiredService<RollbarWorker>());
        services.AddSingleton<IRollbarDeliveryStatistics>(provider => provider.GetRequiredService<RollbarWorker>());
        services.AddHostedService(provider => provider.GetRequiredService<RollbarWorker>());
        services.AddHostedService<RollbarGlobalExceptionObserver>();
        services.AddSingleton<ILoggerProvider, RollbarLoggerProvider>();
        return services;
    }
}
