namespace ExpenseTracker.Infrastructure.Identity;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;

    // Never in source control: user-secrets locally, an environment variable in production.
    public string SecretKey { get; set; } = string.Empty;

    public int ExpiryMinutes { get; set; } = 60;
}
