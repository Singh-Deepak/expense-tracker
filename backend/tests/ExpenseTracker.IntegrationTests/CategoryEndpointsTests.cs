using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Categories;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Entities;
using ExpenseTracker.Domain.Enums;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.IntegrationTests;

public class CategoryEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // The API writes enums as text ("Cash"), so reading expenses back needs the same converter.
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private static async Task<List<CategoryDto>> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories"))!;

    private static async Task<CategoryDto> CreateAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/categories", new CategoryRequest(name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CategoryDto>())!;
    }

    private static async Task AddExpenseAsync(HttpClient client, int categoryId, string title = "Item")
    {
        var response = await client.PostAsJsonAsync("/api/expenses",
            new ExpenseRequest(title, null, 10m, categoryId, new DateOnly(2026, 3, 15), PaymentMethod.Cash, null), Json);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<ValidationProblemDetails> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;

    // ---------- Authentication ----------

    [Fact]
    public async Task AllEndpoints_WithoutToken_ReturnUnauthorized()
    {
        var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/categories", new CategoryRequest("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync("/api/categories/1", new CategoryRequest("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync("/api/categories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest([1]))).StatusCode);
    }

    // ---------- Defaults ----------

    [Fact]
    public async Task NewUser_StartsWithTheTenDefaultsInOrder()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var categories = await ListAsync(client);

        Assert.Equal(DefaultCategories.Names, categories.Select(c => c.Name));
        Assert.Equal(Enumerable.Range(0, 10), categories.Select(c => c.SortOrder));
        Assert.All(categories, c => Assert.Equal(0, c.ExpenseCount));
    }

    [Fact]
    public async Task EveryUserGetsTheirOwnCopies_WithDifferentIds()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();

        var aliceIds = (await ListAsync(alice)).Select(c => c.Id).ToHashSet();
        var bobIds = (await ListAsync(bob)).Select(c => c.Id).ToHashSet();

        Assert.Equal(10, aliceIds.Count);
        Assert.Empty(aliceIds.Intersect(bobIds));
    }

    [Fact]
    public async Task UserWithoutCategories_IsGivenTheDefaultsOnNextRead()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var me = await client.GetFromJsonAsync<UserProfileDto>("/api/auth/me");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Categories.RemoveRange(db.Categories.Where(c => c.UserId == me!.Id));
            await db.SaveChangesAsync();
        }

        var categories = await ListAsync(client);

        Assert.Equal(DefaultCategories.Names, categories.Select(c => c.Name));
    }

    // ---------- Create ----------

    [Fact]
    public async Task Create_AppendsToTheEndWithTrimmedName()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var created = await CreateAsync(client, "  Pets  ");

        Assert.Equal("Pets", created.Name);
        var all = await ListAsync(client);
        Assert.Equal(11, all.Count);
        Assert.Equal("Pets", all[^1].Name);
        Assert.Equal(10, all[^1].SortOrder);
    }

    [Theory]
    [InlineData("Food")]
    [InlineData("food")]
    [InlineData("  FOOD  ")]
    public async Task Create_WithADuplicateName_IsRejectedIgnoringCase(string name)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/categories", new CategoryRequest(name));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("name", (await ProblemAsync(response)).Errors.Keys);
    }

    [Fact]
    public async Task TwoUsers_CanUseTheSameCustomName()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();

        await CreateAsync(alice, "Pets");
        var bobPets = await CreateAsync(bob, "Pets");

        Assert.Equal("Pets", bobPets.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_WithABlankName_IsRejected(string name)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/categories", new CategoryRequest(name));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithATooLongName_IsRejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/categories", new CategoryRequest(new string('x', 101)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_StopsAtTheMaximumNumberOfCategories()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        for (var i = 0; i < DefaultCategories.MaxPerUser - 10; i++)
            await CreateAsync(client, $"Extra {i}");

        var response = await client.PostAsJsonAsync("/api/categories", new CategoryRequest("One too many"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(DefaultCategories.MaxPerUser, (await ListAsync(client)).Count);
    }

    // ---------- Rename ----------

    [Fact]
    public async Task Rename_ChangesTheNameEverywhereItIsShown()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var food = (await ListAsync(client)).Single(c => c.Name == "Food");
        await AddExpenseAsync(client, food.Id);

        var response = await client.PutAsJsonAsync($"/api/categories/{food.Id}", new CategoryRequest("Groceries & Dining"));
        var updated = await response.Content.ReadFromJsonAsync<CategoryDto>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Groceries & Dining", updated!.Name);
        Assert.Equal(1, updated.ExpenseCount);
        var page = await client.GetFromJsonAsync<PagedResult<ExpenseDto>>("/api/expenses", Json);
        Assert.Equal("Groceries & Dining", page!.Items.Single().CategoryName);
    }

    [Fact]
    public async Task Rename_ToAnExistingName_IsRejected_ButKeepingTheSameNameIsFine()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var categories = await ListAsync(client);
        var food = categories.Single(c => c.Name == "Food");

        var clash = await client.PutAsJsonAsync($"/api/categories/{food.Id}", new CategoryRequest("rent"));
        var same = await client.PutAsJsonAsync($"/api/categories/{food.Id}", new CategoryRequest("FOOD"));

        Assert.Equal(HttpStatusCode.BadRequest, clash.StatusCode);
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
    }

    [Fact]
    public async Task OtherUser_CannotRenameOrDelete_AndGetsNotFound()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var mallory = await factory.CreateAuthenticatedClientAsync();
        var aliceFood = (await ListAsync(alice)).Single(c => c.Name == "Food");

        var rename = await mallory.PutAsJsonAsync($"/api/categories/{aliceFood.Id}", new CategoryRequest("Hacked"));
        var delete = await mallory.DeleteAsync($"/api/categories/{aliceFood.Id}");

        Assert.Equal(HttpStatusCode.NotFound, rename.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Contains(await ListAsync(alice), c => c.Id == aliceFood.Id && c.Name == "Food");
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_RemovesAnUnusedCategory()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var pets = await CreateAsync(client, "Pets");

        var response = await client.DeleteAsync($"/api/categories/{pets.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(await ListAsync(client), c => c.Id == pets.Id);
    }

    [Fact]
    public async Task Delete_IsBlockedWhileExpensesUseTheCategory()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var food = (await ListAsync(client)).Single(c => c.Name == "Food");
        await AddExpenseAsync(client, food.Id);
        await AddExpenseAsync(client, food.Id);

        var response = await client.DeleteAsync($"/api/categories/{food.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("2 expenses use this category", problem!.Detail);
        Assert.Equal(2, (await ListAsync(client)).Single(c => c.Id == food.Id).ExpenseCount);
    }

    [Fact]
    public async Task Delete_BecomesPossibleOnceTheExpensesAreGone()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var food = (await ListAsync(client)).Single(c => c.Name == "Food");
        await AddExpenseAsync(client, food.Id);
        var expenseId = (await client.GetFromJsonAsync<PagedResult<ExpenseDto>>("/api/expenses", Json))!.Items.Single().ExpenseId;
        await client.DeleteAsync($"/api/expenses/{expenseId}");

        var response = await client.DeleteAsync($"/api/categories/{food.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_NeverRemovesTheLastCategory()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var all = await ListAsync(client);
        foreach (var category in all.Skip(1))
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/categories/{category.Id}")).StatusCode);

        var response = await client.DeleteAsync($"/api/categories/{all[0].Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(await ListAsync(client));
    }

    // ---------- Reorder ----------

    [Fact]
    public async Task Reorder_ChangesTheOrderAndItPersists()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var reversed = (await ListAsync(client)).Select(c => c.Id).Reverse().ToList();

        var response = await client.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest(reversed));
        var returned = await response.Content.ReadFromJsonAsync<List<CategoryDto>>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(reversed, returned!.Select(c => c.Id));
        Assert.Equal(reversed, (await ListAsync(client)).Select(c => c.Id));
        Assert.Equal("Other", (await ListAsync(client))[0].Name);
    }

    [Fact]
    public async Task Reorder_KeepsTheNewOrder_WhenACategoryIsAddedLater()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var ids = (await ListAsync(client)).Select(c => c.Id).Reverse().ToList();
        await client.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest(ids));

        await CreateAsync(client, "Pets");

        var names = (await ListAsync(client)).Select(c => c.Name).ToList();
        Assert.Equal("Other", names[0]);
        Assert.Equal("Pets", names[^1]);
    }

    [Fact]
    public async Task Reorder_OnlyAffectsTheCaller()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        var reversed = (await ListAsync(alice)).Select(c => c.Id).Reverse().ToList();

        await alice.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest(reversed));

        Assert.Equal(DefaultCategories.Names, (await ListAsync(bob)).Select(c => c.Name));
    }

    [Fact]
    public async Task Reorder_WithAnIncompleteDuplicateOrForeignList_IsRejected()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        var ids = (await ListAsync(alice)).Select(c => c.Id).ToList();
        var bobId = (await ListAsync(bob)).First().Id;

        var missing = await alice.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest(ids.Skip(1).ToList()));
        var duplicate = await alice.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest(ids.Append(ids[0]).ToList()));
        var foreign = await alice.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest(ids.Skip(1).Append(bobId).ToList()));
        var empty = await alice.PutAsJsonAsync("/api/categories/order", new ReorderCategoriesRequest([]));

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(DefaultCategories.Names, (await ListAsync(alice)).Select(c => c.Name));
    }

    // ---------- Using categories ----------

    [Fact]
    public async Task ExpenseCount_ReflectsTheExpensesInEachCategory()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var categories = await ListAsync(client);
        var food = categories.Single(c => c.Name == "Food");
        await AddExpenseAsync(client, food.Id);
        await AddExpenseAsync(client, food.Id);

        var after = await ListAsync(client);

        Assert.Equal(2, after.Single(c => c.Name == "Food").ExpenseCount);
        Assert.Equal(0, after.Single(c => c.Name == "Travel").ExpenseCount);
    }

    [Fact]
    public async Task ACustomCategory_CanBeUsedForExpensesAndAppearsInSummaries()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var pets = await CreateAsync(client, "Pets");
        await AddExpenseAsync(client, pets.Id, "Dog food");

        var summary = await client.GetFromJsonAsync<ExpenseTracker.Application.Summary.MonthlySummaryDto>("/api/summary/monthly?year=2026&month=3", Json);

        Assert.Equal("Pets", summary!.HighestCategory!.CategoryName);
    }
}
