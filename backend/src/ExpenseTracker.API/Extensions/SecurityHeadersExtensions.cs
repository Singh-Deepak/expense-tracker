namespace ExpenseTracker.API.Extensions;

public static class SecurityHeadersExtensions
{
    // Headers that tell browsers how to treat the API's responses. Added when the response starts,
    // so they are present on success responses, errors and rate-limit rejections alike.
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";               // never guess a content type
                headers["X-Frame-Options"] = "DENY";                         // cannot be embedded in a frame
                headers["Referrer-Policy"] = "no-referrer";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

                // The API only returns JSON, so nothing may load or run from its responses.
                // Swagger UI (development only) needs scripts and styles, so it is exempt.
                if (!context.Request.Path.StartsWithSegments("/swagger"))
                    headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

                // Financial data must not be kept by browser or proxy caches.
                if (context.Request.Path.StartsWithSegments("/api"))
                    headers.CacheControl = "no-store";

                return Task.CompletedTask;
            });

            await next();
        });
}
