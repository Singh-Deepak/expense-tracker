using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.IntegrationTests;

public class AccountDeletionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static async Task AddExpenseAsync(HttpClient client, string title)
    {
        var food = await client.CategoryIdAsync("Food");
        (await client.PostAsJsonAsync("/api/expenses",
            new ExpenseRequest(title, null, 10m, food, new DateOnly(2026, 3, 1), PaymentMethod.Cash, null), Json)).EnsureSuccessStatusCode();
    }

    private async Task<(int Users, int Expenses, int Categories)> CountsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Users.CountAsync(), await db.Expenses.CountAsync(), await db.Categories.CountAsync());
    }

    [Fact]
    public async Task Delete_RemovesTheUserAndAllTheirData_ButNothingOfOtherUsers()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        await AddExpenseAsync(alice, "Alice 1");
        await AddExpenseAsync(alice, "Alice 2");
        await AddExpenseAsync(bob, "Bob 1");
        var before = await CountsAsync();

        var response = await alice.DeleteAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var after = await CountsAsync();
        Assert.Equal(before.Users - 1, after.Users);
        Assert.Equal(before.Expenses - 2, after.Expenses);
        Assert.Equal(before.Categories - 10, after.Categories); // the ten defaults every user gets

        var bobExpenses = await bob.GetFromJsonAsync<PagedResult<ExpenseDto>>("/api/expenses", Json);
        Assert.Equal("Bob 1", Assert.Single(bobExpenses!.Items).Title);
        Assert.Equal(10, (await bob.GetFromJsonAsync<List<ExpenseTracker.Application.Categories.CategoryDto>>("/api/categories"))!.Count);
    }

    [Fact]
    public async Task OldToken_IsRejectedAfterDeletion()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode); // warms the existence cache

        await client.DeleteAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/expenses")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync("/api/auth/me")).StatusCode); // idempotent for the client
    }

    [Fact]
    public async Task LoginFails_AfterDeletion_AndTheEmailCanBeRegisteredAgain()
    {
        var anonymous = factory.CreateClient();
        var email = $"gone-{Guid.NewGuid():N}@example.com";
        var register = await anonymous.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Gone", email, "Passw0rdOk"));
        var token = (await register.Content.ReadFromJsonAsync<AuthResponse>())!.Token;
        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.SendAsync(request)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Passw0rdOk"))).StatusCode);
        var again = await anonymous.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Back", email, "Passw0rdOk"));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task NewAccountWithSameEmail_StartsEmpty()
    {
        var anonymous = factory.CreateClient();
        var email = $"fresh-{Guid.NewGuid():N}@example.com";
        var first = await anonymous.PostAsJsonAsync("/api/auth/register", new RegisterRequest("One", email, "Passw0rdOk"));
        var firstClient = factory.CreateClient();
        firstClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await first.Content.ReadFromJsonAsync<AuthResponse>())!.Token);
        await AddExpenseAsync(firstClient, "Old data");
        await firstClient.DeleteAsync("/api/auth/me");

        var second = await anonymous.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Two", email, "Passw0rdOk"));
        var secondClient = factory.CreateClient();
        secondClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await second.Content.ReadFromJsonAsync<AuthResponse>())!.Token);

        var expenses = await secondClient.GetFromJsonAsync<PagedResult<ExpenseDto>>("/api/expenses", Json);
        Assert.Empty(expenses!.Items);
    }

    [Fact]
    public async Task Anonymous_Returns401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().DeleteAsync("/api/auth/me")).StatusCode);

    [Fact]
    public async Task Delete_OnlyAffectsTheCaller_EvenIfAnIdIsSuppliedInTheUrl()
    {
        var victim = await factory.CreateAuthenticatedClientAsync();
        var attacker = await factory.CreateAuthenticatedClientAsync();
        var victimId = (await victim.GetFromJsonAsync<UserProfileDto>("/api/auth/me"))!.Id;

        // There is no route that takes an id, so this must not hit the victim.
        var response = await attacker.DeleteAsync($"/api/auth/me/{victimId}");

        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        Assert.Equal(HttpStatusCode.OK, (await victim.GetAsync("/api/auth/me")).StatusCode);
    }
}
