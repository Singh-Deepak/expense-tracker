using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ExpenseTracker.API.Extensions;
using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;
using ExpenseTracker.Infrastructure.Identity;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.IntegrationTests;

// Abuse, throttling, cross-origin access, password storage and hostile input.
public class SecurityAbuseTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // ---------- Rate limiting ----------

    [Fact]
    public async Task Login_IsThrottledAfterTooManyAttempts_WithRetryAfter()
    {
        var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Auth:PermitLimit", "3"));
        var client = limited.CreateClient();
        var attempt = () => client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@example.com", "Wrong-Password1"));

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await attempt()).StatusCode);
        var blocked = await attempt();

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.Contains("Retry-After"));
        var problem = await blocked.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("Too many requests", problem!.Detail);
    }

    [Fact]
    public async Task Registration_ShareTheSameThrottleAsLogin()
    {
        var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Auth:PermitLimit", "2"));
        var client = limited.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            statuses.Add((await client.PostAsJsonAsync("/api/auth/register",
                new RegisterRequest("Spam", $"spam-{Guid.NewGuid():N}@example.com", "Passw0rdOk"))).StatusCode);

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async Task GlobalLimit_AppliesPerUser_SoOneUserCannotBlockAnother()
    {
        var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Global:PermitLimit", "5"));
        var heavy = await limited.CreateAuthenticatedClientAsync();
        var other = await limited.CreateAuthenticatedClientAsync();

        // CategoryIdAsync calls the API once per use; here we call it directly.
        var heavyStatuses = new List<HttpStatusCode>();
        for (var i = 0; i < 7; i++)
            heavyStatuses.Add((await heavy.GetAsync("/api/categories")).StatusCode);

        Assert.Contains(HttpStatusCode.TooManyRequests, heavyStatuses);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync("/api/categories")).StatusCode);
    }

    // ---------- Cross-origin access ----------

    private HttpClient CorsClient() =>
        factory.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", "https://app.example.com")).CreateClient();

    private static HttpRequestMessage Preflight(string origin, string method, string headers = "authorization,content-type")
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/expenses");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", headers);
        return request;
    }

    [Fact]
    public async Task Cors_AllowsTheConfiguredOrigin_OnlyForTheExpectedMethodsAndHeaders()
    {
        var response = await CorsClient().SendAsync(Preflight("https://app.example.com", "POST"));

        Assert.Equal("https://app.example.com", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains("authorization", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("*", response.Headers.GetValues("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("https://evil.example.com")]
    [InlineData("http://app.example.com")]        // same host, wrong scheme
    [InlineData("https://app.example.com.evil.io")] // look-alike host
    [InlineData("null")]
    public async Task Cors_RefusesOtherOrigins(string origin)
    {
        var response = await CorsClient().SendAsync(Preflight(origin, "POST"));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_DoesNotPermitMethodsAndHeadersTheAppNeverUses()
    {
        var client = CorsClient();

        var patch = await client.SendAsync(Preflight("https://app.example.com", "PATCH"));
        var customHeader = await client.SendAsync(Preflight("https://app.example.com", "GET", "x-evil-header"));

        // A browser only sends the real request if the preflight response lists the method and headers it asked for.
        string Listed(HttpResponseMessage r, string header) =>
            r.Headers.TryGetValues(header, out var values) ? string.Join(",", values) : "";
        Assert.DoesNotContain("PATCH", Listed(patch, "Access-Control-Allow-Methods"), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("x-evil-header", Listed(customHeader, "Access-Control-Allow-Headers"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cors_WithNoConfiguredOrigins_AllowsNobody()
    {
        var response = await factory.CreateClient().SendAsync(Preflight("https://app.example.com", "POST"));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://*.example.com")]
    [InlineData("https://app.example.com/")]      // a trailing slash never matches a real Origin header
    [InlineData("https://app.example.com/path")]
    [InlineData("http://app.example.com")]        // plain http is only for localhost
    [InlineData("ftp://app.example.com")]
    [InlineData("not a url")]
    [InlineData("")]
    public void CorsConfiguration_WithAnUnsafeOrInvalidOrigin_RefusesToStart(string origin)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = origin }).Build();

        var error = Assert.Throws<InvalidOperationException>(() => CorsExtensions.GetAllowedOrigins(config));

        Assert.Contains("invalid origin", error.Message);
    }

    [Fact]
    public void CorsConfiguration_AcceptsExactHttpsOriginsAndLocalhost()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:AllowedOrigins:0"] = "https://app.example.com",
            ["Cors:AllowedOrigins:1"] = "http://localhost:4200",
            ["Cors:AllowedOrigins:2"] = "https://APP.example.com", // duplicate ignoring case
        }).Build();

        Assert.Equal(["https://app.example.com", "http://localhost:4200"], CorsExtensions.GetAllowedOrigins(config));
    }

    // ---------- Password storage ----------

    [Fact]
    public async Task Passwords_AreStoredAsSaltedHashes_WithTheConfiguredIterationCount()
    {
        var configured = factory.WithWebHostBuilder(b => b.UseSetting("Identity:PasswordHashIterations", "12345"));
        var client = configured.CreateClient();
        var emails = new[] { $"h1-{Guid.NewGuid():N}@example.com", $"h2-{Guid.NewGuid():N}@example.com" };
        foreach (var email in emails)
            await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Hash", email, "Passw0rdOk"));

        using var scope = configured.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hashes = db.Users.Where(u => emails.Contains(u.Email!)).Select(u => u.PasswordHash!).ToList();

        Assert.Equal(2, hashes.Count);
        Assert.NotEqual(hashes[0], hashes[1]); // same password, different salt
        foreach (var hash in hashes)
        {
            Assert.DoesNotContain("Passw0rdOk", hash);
            var bytes = Convert.FromBase64String(hash);
            Assert.Equal(0x01, bytes[0]); // Identity format version 3
            var iterations = (bytes[5] << 24) | (bytes[6] << 16) | (bytes[7] << 8) | bytes[8];
            Assert.Equal(12345, iterations);
        }
    }

    [Fact]
    public void ProductionPasswordHashing_IsAtLeastTheOwaspMinimum() =>
        Assert.True(SecurityDefaults.PasswordHashIterations >= 210_000);

    // ---------- Hostile input ----------

    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    [Theory]
    [InlineData("{")]                                                                                  // not JSON
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"title\":\"x\",\"amount\":\"abc\",\"categoryId\":1,\"expenseDate\":\"2026-03-01\",\"paymentMethod\":\"Cash\"}")]
    [InlineData("{\"title\":\"x\",\"amount\":5,\"categoryId\":1,\"expenseDate\":\"2026-13-45\",\"paymentMethod\":\"Cash\"}")]
    [InlineData("{\"title\":\"x\",\"amount\":5,\"categoryId\":1,\"expenseDate\":\"2026-03-01\",\"paymentMethod\":\"Bitcoin\"}")]
    [InlineData("{\"title\":\"x\",\"amount\":1e400,\"categoryId\":1,\"expenseDate\":\"2026-03-01\",\"paymentMethod\":\"Cash\"}")]
    [InlineData("{\"title\":\"x\",\"amount\":5,\"categoryId\":99999999999,\"expenseDate\":\"2026-03-01\",\"paymentMethod\":\"Cash\"}")]
    public async Task MalformedExpenseBodies_AreRejectedAsClientErrors_NeverServerErrors(string body)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync("/api/expenses", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.True((int)response.StatusCode is >= 400 and < 500, $"expected a 4xx, got {(int)response.StatusCode}");
    }

    [Fact]
    public async Task WrongContentType_IsRefused()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync("/api/expenses", new StringContent("{}", Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Theory]
    [InlineData("'; DROP TABLE expenses; --")]
    [InlineData("' OR '1'='1")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    public async Task HostileText_IsStoredAndReturnedAsPlainData(string title)
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var request = new ExpenseRequest(title, title, 5m, await client.CategoryIdAsync("Food"), new DateOnly(2026, 3, 1), PaymentMethod.Cash, title);

        var created = await client.PostAsJsonAsync("/api/expenses", request, Json);
        var list = await client.GetAsync($"/api/expenses?search={Uri.EscapeDataString(title)}");
        var page = await list.Content.ReadFromJsonAsync<PagedResult<ExpenseDto>>(Json);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("application/json", list.Content.Headers.ContentType?.MediaType);
        Assert.Equal(title.Trim(), page!.Items.Single().Title);
        // The expenses table is still there and still only shows this user's data.
        Assert.Single((await client.GetFromJsonAsync<PagedResult<ExpenseDto>>("/api/expenses", Json))!.Items);
    }

    [Fact]
    public async Task SearchTreatsPercentAndUnderscoreAsPlainCharacters()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var food = await client.CategoryIdAsync("Food");
        foreach (var title in new[] { "100% juice", "snake_case", "Lunch" })
            await client.PostAsJsonAsync("/api/expenses", new ExpenseRequest(title, null, 5m, food, new DateOnly(2026, 3, 1), PaymentMethod.Cash, null), Json);

        var percent = await client.GetFromJsonAsync<PagedResult<ExpenseDto>>("/api/expenses?search=%25", Json);
        var underscore = await client.GetFromJsonAsync<PagedResult<ExpenseDto>>("/api/expenses?search=_", Json);

        Assert.Equal(["100% juice"], percent!.Items.Select(e => e.Title));
        Assert.Equal(["snake_case"], underscore!.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task OversizedStrings_AreRejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var food = await client.CategoryIdAsync("Food");
        var huge = new string('A', 50_000);

        var response = await client.PostAsJsonAsync("/api/expenses",
            new ExpenseRequest(huge, huge, 5m, food, new DateOnly(2026, 3, 1), PaymentMethod.Cash, huge), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AuthorizationHeader_WithAnotherScheme_IsNotAccepted()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("a@b.c:Passw0rdOk")));

        var response = await client.GetAsync("/api/expenses");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
