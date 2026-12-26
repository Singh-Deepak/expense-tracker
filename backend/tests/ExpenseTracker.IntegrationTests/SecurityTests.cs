using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Expenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ExpenseTracker.IntegrationTests;

// Attack-style tests: each one tries to do something the API must refuse.
public class SecurityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // ---------- Which endpoints are public ----------

    [Fact]
    public void OnlyLoginRegisterAndHealth_AreAnonymous()
    {
        var anonymous = Endpoints()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .SelectMany(e => Methods(e).Select(m => $"{m} /{e.RoutePattern.RawText!.ToLowerInvariant()}"))
            .Order()
            .ToList();

        Assert.Equal(["GET /api/health", "POST /api/auth/login", "POST /api/auth/register"], anonymous);
    }

    [Fact]
    public async Task EveryOtherEndpoint_RejectsAnonymousCallers()
    {
        var client = factory.CreateClient();
        var protectedEndpoints = Endpoints().Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null).ToList();
        Assert.NotEmpty(protectedEndpoints);

        foreach (var endpoint in protectedEndpoints)
        {
            foreach (var method in Methods(endpoint))
            {
                var path = "/" + Regex.Replace(endpoint.RoutePattern.RawText!, @"\{(?<name>[^}:?]+)(:(?<constraint>[^}?]+))?\??\}",
                    m => m.Groups["constraint"].Value == "guid" ? Guid.NewGuid().ToString() : "1");
                using var request = new HttpRequestMessage(new HttpMethod(method), path);
                if (method is "POST" or "PUT")
                    request.Content = JsonContent.Create(new { });

                var response = await client.SendAsync(request);

                Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {path} returned {(int)response.StatusCode}, expected 401");
            }
        }
    }

    private IEnumerable<RouteEndpoint> Endpoints() =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("api/", StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> Methods(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"];

    // ---------- Forged, expired and tampered tokens ----------

    private static string ForgeToken(
        string? key = null, string issuer = ApiFactory.TestIssuer, string audience = ApiFactory.TestAudience,
        string algorithm = SecurityAlgorithms.HmacSha256, Guid? userId = null, TimeSpan? lifetime = null, bool omitExpiry = false)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key ?? ApiFactory.TestJwtKey)), algorithm),
            Subject = new ClaimsIdentity([new Claim("sub", (userId ?? Guid.NewGuid()).ToString()), new Claim("email", "x@example.com"), new Claim("name", "X")])
        };

        if (!omitExpiry)
        {
            var span = lifetime ?? TimeSpan.FromMinutes(10);
            // A negative lifetime produces a token that has already expired.
            descriptor.NotBefore = span < TimeSpan.Zero ? DateTime.UtcNow + span - TimeSpan.FromMinutes(5) : null;
            descriptor.Expires = DateTime.UtcNow + span;
        }

        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = !omitExpiry }.CreateToken(descriptor);
    }

    private static string Base64Url(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private async Task<HttpStatusCode> MeStatusAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await factory.CreateClient().SendAsync(request)).StatusCode;
    }

    private async Task<(Guid UserId, string Token)> RegisterAsync()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Sec Tester", $"sec-{Guid.NewGuid():N}@example.com", "Passw0rdOk"));
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        return (auth.User.Id, auth.Token);
    }

    [Fact]
    public async Task ForgedToken_WithTheRightKey_IsAcceptedForARealUser_SoTheNegativeTestsAreMeaningful()
    {
        var (userId, _) = await RegisterAsync();

        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(ForgeToken(userId: userId)));
    }

    [Fact]
    public async Task Token_SignedWithAnotherKey_IsRejected()
    {
        var (userId, _) = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized,
            await MeStatusAsync(ForgeToken(key: new string('x', 64), userId: userId)));
    }

    [Fact]
    public async Task Token_WithWrongIssuerOrAudience_IsRejected()
    {
        var (userId, _) = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(ForgeToken(issuer: "evil.example", userId: userId)));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(ForgeToken(audience: "someone-else", userId: userId)));
    }

    [Fact]
    public async Task ExpiredToken_IsRejected()
    {
        var (userId, _) = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(ForgeToken(userId: userId, lifetime: TimeSpan.FromMinutes(-1))));
    }

    [Fact]
    public async Task TokenWithoutAnExpiry_IsRejected()
    {
        var (userId, _) = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(ForgeToken(userId: userId, omitExpiry: true)));
    }

    [Fact]
    public async Task UnsignedToken_WithAlgNone_IsRejected()
    {
        var (userId, _) = await RegisterAsync();
        var exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds();
        var unsigned = $"{Base64Url("{\"alg\":\"none\",\"typ\":\"JWT\"}")}." +
                       $"{Base64Url($"{{\"sub\":\"{userId}\",\"iss\":\"{ApiFactory.TestIssuer}\",\"aud\":\"{ApiFactory.TestAudience}\",\"exp\":{exp}}}")}.";

        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(unsigned));
    }

    [Fact]
    public async Task Token_SignedWithADifferentAlgorithm_IsRejectedEvenWithTheRightKey()
    {
        var (userId, _) = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized,
            await MeStatusAsync(ForgeToken(algorithm: SecurityAlgorithms.HmacSha512, userId: userId)));
    }

    [Fact]
    public async Task Token_WithEditedPayload_IsRejected()
    {
        var (_, validToken) = await RegisterAsync();
        var (victimId, _) = await RegisterAsync();
        var parts = validToken.Split('.');
        // Keep the real header and signature, but claim to be someone else.
        var payload = Encoding.UTF8.GetString(Convert.FromBase64String(PadBase64(parts[1])))
            .Replace(ExtractSub(validToken), victimId.ToString());
        var tampered = $"{parts[0]}.{Base64Url(payload)}.{parts[2]}";

        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(tampered));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("a.b.c")]
    public async Task MalformedTokens_AreRejected(string token) =>
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(token));

    private static string PadBase64(string value) =>
        value.Replace('-', '+').Replace('_', '/').PadRight(value.Length + (4 - value.Length % 4) % 4, '=');

    private static string ExtractSub(string token) =>
        new JsonWebTokenHandler().ReadJsonWebToken(token).Subject;

    // ---------- Login does not reveal which emails exist ----------

    [Fact]
    public async Task Login_UnknownEmailAndWrongPassword_LookIdentical()
    {
        var client = factory.CreateClient();
        var email = $"known-{Guid.NewGuid():N}@example.com";
        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Known", email, "Passw0rdOk"));

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Wrong-Password1"));
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest($"nobody-{Guid.NewGuid():N}@example.com", "Wrong-Password1"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(wrongPassword.StatusCode, unknownEmail.StatusCode);
        var a = await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>();
        var b = await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(a!.Detail, b!.Detail);
        Assert.Equal(a.Title, b.Title);
    }

    // ---------- Responses never leak internals ----------

    private sealed class ExplodingExpenseService(Exception failure) : IExpenseService
    {
        public Task<PagedResult<ExpenseDto>> GetPagedAsync(ExpenseQuery query, CancellationToken ct = default) => throw failure;
        public Task<ExpenseDto> GetByIdAsync(Guid id, CancellationToken ct = default) => throw failure;
        public Task<MonthlyExpensesDto> GetMonthlyAsync(MonthlyQuery query, CancellationToken ct = default) => throw failure;
        public Task<ExpenseDto> CreateAsync(ExpenseRequest request, CancellationToken ct = default) => throw failure;
        public Task<ExpenseDto> UpdateAsync(Guid id, ExpenseRequest request, CancellationToken ct = default) => throw failure;
        public Task DeleteAsync(Guid id, CancellationToken ct = default) => throw failure;
    }

    private async Task<HttpResponseMessage> GetExpensesWhenTheServiceThrowsAsync(Exception failure)
    {
        var failing = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IExpenseService>();
            services.AddScoped<IExpenseService>(_ => new ExplodingExpenseService(failure));
        }));
        var client = failing.CreateClient();
        var register = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Err", $"err-{Guid.NewGuid():N}@example.com", "Passw0rdOk"));
        var token = (await register.Content.ReadFromJsonAsync<AuthResponse>())!.Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.GetAsync("/api/expenses");
    }

    [Fact]
    public async Task UnexpectedErrors_ReturnAGenericProblem_WithoutDetailsOrStackTraces()
    {
        var response = await GetExpensesWhenTheServiceThrowsAsync(new InvalidOperationException(
            "Npgsql failed. Host=db.internal;Password=super-secret-db-password at ExpenseTracker.Infrastructure.Secret.Method()"));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("An unexpected error occurred.", body);
        Assert.DoesNotContain("super-secret-db-password", body);
        Assert.DoesNotContain("db.internal", body);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("ExpenseTracker.Infrastructure", body);
        Assert.DoesNotContain(" at ", body);
    }

    [Fact]
    public async Task RequestsTheServerRefusesToRead_AreClientErrors_NotServerErrors()
    {
        // This is what Kestrel throws for a body over the size limit; a real server refused the 2 MB request with a 500 before this was handled.
        var tooLarge = await GetExpensesWhenTheServiceThrowsAsync(new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge));
        var malformed = await GetExpensesWhenTheServiceThrowsAsync(new BadHttpRequestException("Invalid request line: secret-internal-detail", StatusCodes.Status400BadRequest));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        Assert.Contains("The request is too large.", await tooLarge.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.DoesNotContain("secret-internal-detail", await malformed.Content.ReadAsStringAsync());
    }

    // ---------- Security headers ----------

    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/expenses")]      // 401 response
    [InlineData("/api/does-not-exist")] // 404 response
    public async Task Responses_CarryTheSecurityHeaders(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("camera=()", response.Headers.GetValues("Permissions-Policy").Single());
        Assert.Contains("no-store", response.Headers.GetValues("Cache-Control").Single());
    }
}
