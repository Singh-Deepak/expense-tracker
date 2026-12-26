using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.IntegrationTests;

public class ExpenseEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Food = "Food";
    private const string Travel = "Travel";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    // Categories are per user, so a draft names the category and is turned into a request for a specific user.
    private record Draft(string Title, decimal Amount, string Category, string Date);

    private static Draft NewExpense(string title = "Lunch", decimal amount = 12.50m, string category = Food, string date = "2026-03-15") =>
        new(title, amount, category, date);

    private static async Task<ExpenseRequest> BuildAsync(HttpClient client, Draft draft, int? categoryIdOverride = null) =>
        new(draft.Title, "desc", draft.Amount, categoryIdOverride ?? await client.CategoryIdAsync(draft.Category),
            DateOnly.Parse(draft.Date), PaymentMethod.Cash, "notes");

    private static async Task<ExpenseDto> CreateAsync(HttpClient client, Draft draft)
    {
        var response = await client.PostAsJsonAsync("/api/expenses", await BuildAsync(client, draft), Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ExpenseDto>(Json))!;
    }

    private static async Task<PagedResult<ExpenseDto>> ListAsync(HttpClient client, string queryString = "")
    {
        var result = await client.GetFromJsonAsync<PagedResult<ExpenseDto>>($"/api/expenses{queryString}", Json);
        return result!;
    }

    // ---------- Authentication ----------

    [Fact]
    public async Task AllEndpoints_WithoutToken_ReturnUnauthorized()
    {
        var anonymous = factory.CreateClient();
        var request = new ExpenseRequest("x", null, 1m, 1, new DateOnly(2026, 3, 15), PaymentMethod.Cash, null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/expenses")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/expenses/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/expenses", request, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync($"/api/expenses/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/categories")).StatusCode);
    }

    // ---------- CRUD ----------

    [Fact]
    public async Task Create_ThenGet_ReturnsTheExpense()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var created = await CreateAsync(client, NewExpense("Coffee beans", 8.75m, Food, "2026-04-02"));
        var fetched = await client.GetFromJsonAsync<ExpenseDto>($"/api/expenses/{created.ExpenseId}", Json);

        Assert.Equal("Coffee beans", fetched!.Title);
        Assert.Equal(8.75m, fetched.Amount);
        Assert.Equal("Food", fetched.CategoryName);
        Assert.Equal(new DateOnly(2026, 4, 2), fetched.ExpenseDate);
        Assert.Equal(PaymentMethod.Cash, fetched.PaymentMethod);
    }

    [Fact]
    public async Task Update_ChangesFieldsAndUpdatedAt()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var created = await CreateAsync(client, NewExpense());

        var response = await client.PutAsJsonAsync($"/api/expenses/{created.ExpenseId}",
            await BuildAsync(client, NewExpense("Dinner", 40m, Travel, "2026-03-16")), Json);
        var updated = await response.Content.ReadFromJsonAsync<ExpenseDto>(Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Dinner", updated!.Title);
        Assert.Equal("Travel", updated.CategoryName);
        Assert.Equal(created.CreatedAt, updated.CreatedAt);
        Assert.True(updated.UpdatedAt >= created.UpdatedAt);
    }

    [Fact]
    public async Task Delete_RemovesTheExpense()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var created = await CreateAsync(client, NewExpense());

        var delete = await client.DeleteAsync($"/api/expenses/{created.ExpenseId}");
        var afterwards = await client.GetAsync($"/api/expenses/{created.ExpenseId}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterwards.StatusCode);
    }

    // ---------- User data isolation ----------

    [Fact]
    public async Task List_ReturnsOnlyTheCallersExpenses()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(alice, NewExpense("Alice rent"));
        await CreateAsync(bob, NewExpense("Bob groceries"));

        var aliceList = await ListAsync(alice);
        var bobList = await ListAsync(bob);

        Assert.Equal(["Alice rent"], aliceList.Items.Select(e => e.Title));
        Assert.Equal(["Bob groceries"], bobList.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task OtherUser_CannotReadUpdateOrDelete_AndGetsNotFound()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var mallory = await factory.CreateAuthenticatedClientAsync();
        var aliceExpense = await CreateAsync(alice, NewExpense("Private"));

        var read = await mallory.GetAsync($"/api/expenses/{aliceExpense.ExpenseId}");
        var update = await mallory.PutAsJsonAsync($"/api/expenses/{aliceExpense.ExpenseId}",
            await BuildAsync(mallory, NewExpense("Hacked")), Json);
        var delete = await mallory.DeleteAsync($"/api/expenses/{aliceExpense.ExpenseId}");

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);

        // The owner's data is untouched.
        var stillThere = await alice.GetFromJsonAsync<ExpenseDto>($"/api/expenses/{aliceExpense.ExpenseId}", Json);
        Assert.Equal("Private", stillThere!.Title);
    }

    [Fact]
    public async Task Create_IgnoresAnyUserIdSentByTheClient()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();

        var body = JsonContent.Create(new
        {
            title = "Sneaky",
            amount = 5,
            categoryId = await alice.CategoryIdAsync(Food),
            expenseDate = "2026-03-15",
            paymentMethod = "Cash",
            userId = Guid.NewGuid()
        });
        var response = await alice.PostAsync("/api/expenses", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single((await ListAsync(alice)).Items);
        Assert.Empty((await ListAsync(bob)).Items);
    }

    [Fact]
    public async Task Create_WithAnotherUsersCategory_IsRejected()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var mallory = await factory.CreateAuthenticatedClientAsync();
        var alicesFood = await alice.CategoryIdAsync(Food);

        var response = await mallory.PostAsJsonAsync("/api/expenses",
            await BuildAsync(mallory, NewExpense(), categoryIdOverride: alicesFood), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("categoryId", problem!.Errors.Keys);
    }

    // ---------- Validation ----------

    [Theory]
    [InlineData("", 10, false)]          // empty title
    [InlineData("Valid", 0, false)]      // zero amount
    [InlineData("Valid", -5, false)]     // negative amount
    [InlineData("Valid", 10.999, false)] // too many decimals
    [InlineData("Valid", 10, true)]      // no category chosen
    public async Task Create_WithInvalidData_ReturnsBadRequest(string title, double amount, bool noCategory)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var request = await BuildAsync(client, NewExpense(title, (decimal)amount), noCategory ? 0 : null);
        var response = await client.PostAsJsonAsync("/api/expenses", request, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithUnknownCategory_ReturnsFieldError()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/expenses", await BuildAsync(client, NewExpense(), categoryIdOverride: 999_999), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("categoryId", problem!.Errors.Keys);
    }

    // ---------- Search, filter, sort, paging ----------

    [Fact]
    public async Task List_SearchesTitleCaseInsensitively()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, NewExpense("Grocery run"));
        await CreateAsync(client, NewExpense("Cinema"));

        var result = await ListAsync(client, "?search=GROCERY");

        Assert.Equal(["Grocery run"], result.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task List_FiltersByCategory()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, NewExpense("Meal", category: Food));
        await CreateAsync(client, NewExpense("Flight", category: Travel));
        var travelId = await client.CategoryIdAsync(Travel);

        var result = await ListAsync(client, $"?categoryId={travelId}");

        Assert.Equal(["Flight"], result.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task List_FiltersByInclusiveDateRange()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, NewExpense("Before", date: "2026-01-31"));
        await CreateAsync(client, NewExpense("First", date: "2026-02-01"));
        await CreateAsync(client, NewExpense("Last", date: "2026-02-28"));
        await CreateAsync(client, NewExpense("After", date: "2026-03-01"));

        var result = await ListAsync(client, "?dateFrom=2026-02-01&dateTo=2026-02-28&sortDirection=asc");

        Assert.Equal(["First", "Last"], result.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task List_SortsByAmountAndByDate()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, NewExpense("Mid", 50m, date: "2026-02-10"));
        await CreateAsync(client, NewExpense("Small", 5m, date: "2026-03-10"));
        await CreateAsync(client, NewExpense("Big", 500m, date: "2026-01-10"));

        var byAmountAsc = await ListAsync(client, "?sortBy=amount&sortDirection=asc");
        var byDateDesc = await ListAsync(client, "?sortBy=date&sortDirection=desc");

        Assert.Equal(["Small", "Mid", "Big"], byAmountAsc.Items.Select(e => e.Title));
        Assert.Equal(["Small", "Mid", "Big"], byDateDesc.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task List_PaginatesAndReportsTotals()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        for (var i = 1; i <= 5; i++)
            await CreateAsync(client, NewExpense($"Item {i}", date: $"2026-03-0{i}"));

        var page1 = await ListAsync(client, "?pageSize=2&page=1&sortDirection=asc");
        var page3 = await ListAsync(client, "?pageSize=2&page=3&sortDirection=asc");

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(["Item 1", "Item 2"], page1.Items.Select(e => e.Title));
        Assert.Equal(["Item 5"], page3.Items.Select(e => e.Title));
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=1000")]
    [InlineData("?sortBy=title")]
    [InlineData("?dateFrom=2026-03-10&dateTo=2026-03-01")]
    public async Task List_WithInvalidQuery_ReturnsBadRequest(string queryString)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"/api/expenses{queryString}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
