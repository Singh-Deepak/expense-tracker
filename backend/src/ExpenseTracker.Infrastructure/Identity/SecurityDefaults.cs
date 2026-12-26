namespace ExpenseTracker.Infrastructure.Identity;

public static class SecurityDefaults
{
    // PBKDF2 iterations for password hashing (Identity's default is 100,000). 210,000 follows the OWASP guidance
    // for PBKDF2-HMAC-SHA512. Existing hashes keep working and are upgraded automatically the next time a user logs in.
    public const int PasswordHashIterations = 210_000;

    // A signing key shorter than this is too weak for HMAC-SHA256.
    public const int MinimumJwtKeyLength = 32;
}
