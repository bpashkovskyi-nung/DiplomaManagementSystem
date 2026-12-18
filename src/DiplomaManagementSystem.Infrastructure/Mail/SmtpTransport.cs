using DiplomaManagementSystem.Application.Options;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

using MimeKit;

namespace DiplomaManagementSystem.Infrastructure.Mail;

internal interface ISmtpTransport
{
    Task SendAsync(MailOptions mail, MimeMessage mime, CancellationToken cancellationToken);
}

internal sealed class SmtpTransport : ISmtpTransport
{
    public async Task SendAsync(MailOptions mail, MimeMessage mime, CancellationToken cancellationToken)
    {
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
