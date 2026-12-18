using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Infrastructure.Mail;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class SmtpEmailSenderGuardTests
{
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task SendAsync_DisabledOrIncompleteConfiguration_DoesNotConnect(
        bool enabled, bool hasRecipient, bool hasFrom)
    {
        MailOptions options = new()
        {
            Enabled = enabled,
            SmtpHost = "invalid.invalid",
            FromEmail = hasFrom ? "sender@example.invalid" : string.Empty,
        };
        SmtpEmailSender sender = new(Microsoft.Extensions.Options.Options.Create(options), NullLogger<SmtpEmailSender>.Instance, new RecordingTransport());
        EmailMessage message = new(hasRecipient ? ["recipient@example.invalid"] : [], "Test", "Test");
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await sender.SendAsync(message, cancellation.Token);
    }
}

public sealed class SmtpEmailSenderTransportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_TransportOutcome_PropagatesResultAndUsesPreparedMessage(bool fail)
    {
        RecordingTransport transport = new() { Fail = fail };
        SmtpEmailSender sender = new(
            Microsoft.Extensions.Options.Options.Create(new MailOptions
            {
                Enabled = true,
                FromEmail = "sender@example.invalid",
                BccAdmin = false,
            }),
            NullLogger<SmtpEmailSender>.Instance, transport);
        EmailMessage message = new(["user@example.invalid", "USER@example.invalid"], "Subject", "Body",
            ["audit@example.invalid"]);
        using CancellationTokenSource cancellation = new();

        if (fail)
        {
            await Assert.ThrowsAsync<IOException>(() => sender.SendAsync(message, cancellation.Token));
        }
        else
        {
            await sender.SendAsync(message, cancellation.Token);
        }

        Assert.Equal(cancellation.Token, transport.Token);
        Assert.NotNull(transport.Message);
        Assert.Single(transport.Message.To);
        Assert.Single(transport.Message.Bcc);
        Assert.Equal("Subject", transport.Message.Subject);
        Assert.Equal("Body", transport.Message.TextBody);
    }
}

internal sealed class RecordingTransport : ISmtpTransport
{
    public bool Fail { get; init; }
    public MimeKit.MimeMessage? Message { get; private set; }
    public CancellationToken Token { get; private set; }

    public Task SendAsync(MailOptions mail, MimeKit.MimeMessage mime, CancellationToken cancellationToken)
    {
        Message = mime;
        Token = cancellationToken;
        return Fail ? Task.FromException(new IOException("transport failed")) : Task.CompletedTask;
    }
}
