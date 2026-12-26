namespace ExpenseTracker.API.Extensions;

public static class CorsExtensions
{
    public const string PolicyName = "Frontend";

    // Reads Cors:AllowedOrigins and refuses to start on a value that cannot work or would be unsafe.
    // A browser sends the Origin header as scheme + host (+ port), with no path or trailing slash.
    public static string[] GetAllowedOrigins(IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        foreach (var origin in origins)
        {
            var valid = Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
                && !origin.Contains('*')
                && !origin.EndsWith('/')
                && uri.AbsolutePath == "/"
                && string.IsNullOrEmpty(uri.Query)
                && string.IsNullOrEmpty(uri.Fragment);

            if (!valid)
            {
                throw new InvalidOperationException(
                    $"Cors:AllowedOrigins contains an invalid origin '{origin}'. Use an exact origin such as " +
                    "https://app.example.com: https only (http is allowed for localhost), no wildcard, path or trailing slash.");
            }
        }

        return origins.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
