namespace EcommerceApi.Configuration;

public class EmailSettings
{
    public const string SectionName = "Email";
    public string FromName { get; set; } = "NexCart Commerce";
    public string FromAddress { get; set; } = "noreply@nexcart.local";
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string SmtpUsername { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;
    public bool EnableSsl { get; set; } = true;
}
