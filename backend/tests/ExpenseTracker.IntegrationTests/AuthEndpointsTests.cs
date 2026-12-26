using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ExpenseTracker.Application.Auth;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.IntegrationTests;

public class AuthEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ValidPassword = "Passw0rdOk";

    private readonly HttpClient _client = factory.CreateClient();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private Task<HttpResponseMessage> Register(string email, string password = ValidPassword) =>
        _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Test User", email, password));

    [Fact]
    public async Task Register_WithValidData_ReturnsCreatedWithToken()
    {
        var response = await Register(NewEmail());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.False(string.IsNullOrWhiteSpace(body!.Token));
        Assert.True(body.ExpiresAtUtc > DateTime.UtcNow);
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_ReturnsConflict()
    {
        var email = NewEmail();
        await Register(email);

        var response = await Register(email);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("short1A")]
    [InlineData("alllowercase1")]
    [InlineData("NoDigitsHere")]
    public async Task Register_WithWeakPassword_ReturnsBadRequest(string password)
    {
        var response = await Register(NewEmail(), password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithInvalidData_ReturnsFieldErrorsKeyedByJsonName()
    {
        var response = await Register("not-an-email", "abc");

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("email", problem!.Errors.Keys);
        Assert.Contains("password", problem.Errors.Keys);
    }

    [Fact]
    public async Task Login_WithCorrectCredentials_ReturnsToken()
    {
        var email = NewEmail();
        await Register(email);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, ValidPassword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.Equal(email, body!.User.Email);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        var email = NewEmail();
        await Register(email);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Wrong-Password1"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_AfterTooManyFailures_LocksTheAccount()
    {
        var email = NewEmail();
        await Register(email);

        for (var i = 0; i < 5; i++)
            await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Wrong-Password1"));

        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, ValidPassword));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithTamperedToken_ReturnsUnauthorized()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.valid-token");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithValidToken_ReturnsOwnProfile()
    {
        var email = NewEmail();
        var auth = await (await Register(email)).Content.ReadFromJsonAsync<AuthResponse>();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.Equal(email, profile!.Email);
        Assert.Equal(auth.User.Id, profile.Id);
    }
}
