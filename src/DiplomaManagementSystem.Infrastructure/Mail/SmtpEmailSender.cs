using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MimeKit;

namespace DiplomaManagementSystem.Infrastructure.Mail;

internal sealed class SmtpEmailSender(
    IOptions<MailOptions> mailOptions,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        MailOptions mail = mailOptions.Value;
        if (!mail.Enabled)
        {
            return;
        }

        if (message.To.Count == 0)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(mail.SmtpHost)
            || string.IsNullOrWhiteSpace(mail.FromEmail))
        {
            logger.LogWarning("Mail is enabled but SmtpHost/FromEmail is not configured.");
            return;
        }

        MimeMessage mime = new();
        mime.From.Add(new MailboxAddress(
            string.IsNullOrWhiteSpace(mail.FromName) ? mail.FromEmail : mail.FromName,
            mail.FromEmail));

        foreach (string to in message.To.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            mime.To.Add(MailboxAddress.Parse(to));
        }

        if (message.Bcc is not null)
        {
            foreach (string bcc in message.Bcc.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                mime.Bcc.Add(MailboxAddress.Parse(bcc));
            }
        }

        mime.Subject = message.Subject;
        mime.Body = new TextPart("plain")
        {
            Text = message.Body,
        };

        using SmtpClient client = new();
        await client.ConnectAsync(
            mail.SmtpHost,
            mail.SmtpPort,
            SecureSocketOptions.StartTls,
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(mail.Username))
        {
            await client.AuthenticateAsync(mail.Username, mail.Password, cancellationToken);
        }

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
