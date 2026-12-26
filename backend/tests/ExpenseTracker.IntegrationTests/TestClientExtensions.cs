using System.Net.Http.Headers;
using System.Net.Http.Json;
using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Categories;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ExpenseTracker.IntegrationTests;

public static class TestClientExtensions
{
    // Registers a brand-new user and returns a client that sends that user's JWT.
    public static async Task<HttpClient> CreateAuthenticatedClientAsync(this WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("Test User", $"user-{Guid.NewGuid():N}@example.com", "Passw0rdOk"));
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    // Categories belong to each user, so ids differ between users: tests look them up by name.
    public static async Task<int> CategoryIdAsync(this HttpClient client, string name)
    {
        var categories = await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories");
        return categories!.Single(c => c.Name == name).Id;
    }
}
