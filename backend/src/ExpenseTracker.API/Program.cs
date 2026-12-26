using System.Text.Json.Serialization;
using ExpenseTracker.API.Extensions;
using ExpenseTracker.API.Filters;
using ExpenseTracker.API.Middleware;
using ExpenseTracker.API.Services;
using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Common;
using ExpenseTracker.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Don't advertise the server software, and refuse oversized request bodies (the largest real request is a few KB).
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 1_048_576;
});

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddJwtAuthentication();
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);

builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUserService>();

builder.Services.AddControllers(options => options.Filters.Add<ValidationFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the token returned by /api/auth/login."
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

// Allowed origins come from configuration so production can override them via environment variables.
// An invalid value stops the app at startup instead of silently allowing the wrong sites.
var allowedOrigins = CorsExtensions.GetAllowedOrigins(builder.Configuration);
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsExtensions.PolicyName, policy => policy
        .WithOrigins(allowedOrigins)
        .WithHeaders("Authorization", "Content-Type")
        .WithMethods("GET", "POST", "PUT", "DELETE")
        // Lets the browser app read the suggested file name of a download.
        .WithExposedHeaders("Content-Disposition"));
});

// Behind a hosting platform's proxy the app sees the proxy's address and plain HTTP. Turning this on makes it
// use the real client address (needed for rate limiting) and the original scheme. Only enable it when the app is
// reachable solely through that proxy, because the forwarded headers can otherwise be forged.
var useForwardedHeaders = builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled");
if (useForwardedHeaders)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

var app = builder.Build();

if (useForwardedHeaders)
    app.UseForwardedHeaders();

app.UseExceptionHandler();
app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
    app.UseHsts();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Behind the platform's proxy TLS is already terminated and the proxy redirects http to https itself.
// Redirecting here as well would also bounce the platform's plain-HTTP health checks.
if (!useForwardedHeaders)
    app.UseHttpsRedirection();

// Compression is skipped for /api/auth: those responses contain the token, and compressing a response that mixes
// a secret with attacker-influenced text is the BREACH attack. Everything else is plain data.
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api/auth"), branch => branch.UseResponseCompression());

app.UseCors(CorsExtensions.PolicyName);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
