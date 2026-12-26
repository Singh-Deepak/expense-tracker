using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace ExpenseTracker.IntegrationTests;

// Boots the real API with an in-memory database, so tests need neither PostgreSQL nor local user-secrets.
public class ApiFactory : WebApplicationFactory<Program>
{
    // The signing key the test API uses, so security tests can forge tokens with it (or with a different one).
    // 64 characters, so it is also long enough to sign with HS512 in the "wrong algorithm" test.
    public const string TestJwtKey = "test-signing-key-for-integration-tests-only-0123456789abcdefghij";
    public const string TestIssuer = "ExpenseTracker.API";
    public const string TestAudience = "ExpenseTracker.Web";

    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=unused");
        builder.UseSetting("Jwt:SecretKey", TestJwtKey);
        // Most tests register many users and call the API in a tight loop: keep them fast and unthrottled.
        // The security tests use their own factories to check the real limits.
        builder.UseSetting("Identity:PasswordHashIterations", "1000");
        builder.UseSetting("RateLimiting:Auth:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Export:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Global:PermitLimit", "1000000");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }

    // In PostgreSQL the default categories come from the migration; in memory, EnsureCreated applies the same seed data.
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
        return host;
    }
}
