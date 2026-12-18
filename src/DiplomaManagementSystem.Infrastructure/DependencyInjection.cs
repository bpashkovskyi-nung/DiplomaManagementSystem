using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Infrastructure.Mail;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddFileStorage(configuration);
        services.AddPersistence(configuration);
        services.AddTransient<ISmtpTransport, SmtpTransport>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        return services;
    }
}
