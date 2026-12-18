using System.Reflection;

using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Storage.Contracts;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Infrastructure;

public sealed class InfrastructureBoundaryTests
{
    [Theory]
    [InlineData(false, "smtp.example.invalid", "sender@example.invalid", true)]
    [InlineData(true, "", "sender@example.invalid", true)]
    [InlineData(true, "smtp.example.invalid", "", true)]
    [InlineData(true, "smtp.example.invalid", "sender@example.invalid", false)]
    public async Task SendAsync_WithoutEnabledConfiguredRecipients_ReturnsWithoutConnecting(
        bool enabled, string host, string from, bool hasRecipient)
    {
        MailOptions options = new() { Enabled = enabled, SmtpHost = host, FromEmail = from };
        Type type = typeof(DiplomaManagementSystem.Infrastructure.DependencyInjection).Assembly
            .GetType("DiplomaManagementSystem.Infrastructure.Mail.SmtpEmailSender", true)!;
        IEmailSender sender = (IEmailSender)ActivatorUtilities.CreateInstance(
            SafeServices("DiplomaManagementSystem.Infrastructure.Mail.ISmtpTransport").AddSingleton<IOptions<MailOptions>>(Options.Create(options))
                .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>)).BuildServiceProvider(), type);
        await sender.SendAsync(new EmailMessage(hasRecipient ? ["test@example.invalid"] : [], "test", "body"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task FolderExistsAsync_EmptyId_ReturnsFalseWithoutCredentials(string id)
    {
        Type type = typeof(DiplomaManagementSystem.Infrastructure.DependencyInjection).Assembly
            .GetType("DiplomaManagementSystem.Infrastructure.Storage.GoogleDriveFileStorageService", true)!;
        IFileStorageService storage = (IFileStorageService)ActivatorUtilities.CreateInstance(
            SafeServices("DiplomaManagementSystem.Infrastructure.Storage.IGoogleDriveServiceFactory")
                .AddSingleton<IOptions<FileStorageOptions>>(Options.Create(new FileStorageOptions()))
                .AddSingleton<IHostEnvironment>(new HostEnvironment { ContentRootPath = Path.GetTempPath(), ContentRootFileProvider = new NullFileProvider() })
                .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>)).BuildServiceProvider(), type);
        Assert.False(await storage.FolderExistsAsync(id));
    }

    private static ServiceCollection SafeServices(string interfaceName)
    {
        Type contract = typeof(DiplomaManagementSystem.Infrastructure.DependencyInjection).Assembly
            .GetType(interfaceName, true)!;
        object fake = DispatchProxy.Create(contract, typeof(ForbiddenExternalCall));
        ServiceCollection services = new();
        services.AddSingleton(contract, fake);
        return services;
    }

    public class ForbiddenExternalCall : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException("External calls are forbidden in boundary tests.");
    }

    private sealed class HostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
