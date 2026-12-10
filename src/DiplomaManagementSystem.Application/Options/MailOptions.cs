namespace DiplomaManagementSystem.Application.Options;

public sealed class MailOptions
{
    public const string SectionName = "Mail";

    public bool Enabled { get; set; }

    public string SmtpHost { get; set; } = "smtp.gmail.com";

    public int SmtpPort { get; set; } = 587;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromEmail { get; set; } = string.Empty;

    public string FromName { get; set; } = "Система управління випусковими роботами — ІФНТУНГ";

    public string AppBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// When true, every notification email is also BCC'd to <see cref="BccAdminEmail"/>
    /// (or <c>Bootstrap:AdminEmail</c> when empty).
    /// </summary>
    public bool BccAdmin { get; set; } = true;

    public string BccAdminEmail { get; set; } = string.Empty;

    public int MaxRetryAttempts { get; set; } = 5;

    public int InitialRetryDelaySeconds { get; set; } = 5;

    public int MaxRetryDelaySeconds { get; set; } = 300;
}
