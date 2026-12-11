namespace EcommerceApi.Configuration;

public class JwtSettings
{
    public const string SectionName = "Jwt";
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "EcommerceApi";
    public string Audience { get; set; } = "EcommerceFrontend";
    public int ExpirationMinutes { get; set; } = 30;
    public int RefreshTokenDays { get; set; } = 7;
}
