namespace MDMS.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>
    /// Supported values: "Mailbox" (DB preview only), "Smtp" (SMTP only), "Both" (SMTP + DB preview).
    /// </summary>
    public string Mode { get; set; } = "Mailbox";
    public string FromAddress { get; set; } = "noreply@mdms.in";
    public string FromName { get; set; } = "MDMS Notifications";
    public string AppBaseUrl { get; set; } = "http://localhost:5173";
    public string RazorAppBaseUrl { get; set; } = string.Empty;
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string SmtpUsername { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;
    public bool EnableSsl { get; set; } = true;
}
