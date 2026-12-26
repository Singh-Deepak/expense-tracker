using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;

namespace ExpenseTracker.IntegrationTests;

public class MonthlyEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static async Task AddAsync(HttpClient client, string date, decimal amount, string category = "Food", string title = "Item")
    {
        var response = await client.PostAsJsonAsync("/api/expenses",
            new ExpenseRequest(title, null, amount, await client.CategoryIdAsync(category), DateOnly.Parse(date), PaymentMethod.Cash, null), Json);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<MonthlyExpensesDto> GetMonthAsync(HttpClient client, int year, int month, int? categoryId = null)
    {
        var url = $"/api/expenses/monthly?year={year}&month={month}" + (categoryId is null ? "" : $"&categoryId={categoryId}");
        return (await client.GetFromJsonAsync<MonthlyExpensesDto>(url, Json))!;
    }

    [Fact]
    public async Task Monthly_WithoutToken_ReturnsUnauthorized()
    {
        var response = await factory.CreateClient().GetAsync("/api/expenses/monthly?year=2026&month=3");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Monthly_IncludesFirstAndLastDay_ButNotNeighbouringMonths()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "2026-02-28", 1m, title: "Feb last");
        await AddAsync(client, "2026-03-01", 10m, title: "Mar first");
        await AddAsync(client, "2026-03-31", 20m, title: "Mar last");
        await AddAsync(client, "2026-04-01", 5m, title: "Apr first");

        var march = await GetMonthAsync(client, 2026, 3);

        Assert.Equal(30m, march.TotalAmount);
        Assert.Equal(2, march.ExpenseCount);
        Assert.Equal(["Mar last", "Mar first"], march.Expenses.Select(e => e.Title));
        Assert.Equal(31, march.DailyBreakdown.Count);
    }

    [Fact]
    public async Task Monthly_DecemberStopsBeforeJanuaryOfNextYear()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "2026-12-31", 7m, title: "New Year's Eve");
        await AddAsync(client, "2027-01-01", 9m, title: "New Year's Day");

        var december = await GetMonthAsync(client, 2026, 12);
        var january = await GetMonthAsync(client, 2027, 1);

        Assert.Equal(["New Year's Eve"], december.Expenses.Select(e => e.Title));
        Assert.Equal(["New Year's Day"], january.Expenses.Select(e => e.Title));
    }

    [Fact]
    public async Task Monthly_HandlesLeapDay()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "2024-02-29", 3m);

        var february = await GetMonthAsync(client, 2024, 2);

        Assert.Equal(29, february.DailyBreakdown.Count);
        Assert.Equal(3m, february.DailyBreakdown[28].Total);
    }

    [Fact]
    public async Task Monthly_ReportsCategoryAndDailyBreakdowns()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "2026-05-10", 60m, category: "Food");
        await AddAsync(client, "2026-05-10", 40m, category: "Travel");

        var report = await GetMonthAsync(client, 2026, 5);

        Assert.Equal(100m, report.TotalAmount);
        Assert.Equal(["Food", "Travel"], report.CategoryBreakdown.Select(c => c.CategoryName));
        Assert.Equal(60m, report.CategoryBreakdown[0].Percentage);
        Assert.Equal(100m, report.DailyBreakdown.Single(d => d.Date == new DateOnly(2026, 5, 10)).Total);
    }

    [Fact]
    public async Task Monthly_WithCategoryFilter_NarrowsTheListButKeepsTheBreakdown()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "2026-05-10", 60m, category: "Food", title: "Meal");
        await AddAsync(client, "2026-05-11", 40m, category: "Travel", title: "Flight");

        var report = await GetMonthAsync(client, 2026, 5, categoryId: await client.CategoryIdAsync("Travel"));

        Assert.Equal(["Flight"], report.Expenses.Select(e => e.Title));
        Assert.Equal(40m, report.TotalAmount);
        Assert.Equal(2, report.CategoryBreakdown.Count);
    }

    [Fact]
    public async Task Monthly_OnlyCountsTheCallersExpenses()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(alice, "2026-06-05", 100m);
        await AddAsync(bob, "2026-06-05", 7m);

        var aliceReport = await GetMonthAsync(alice, 2026, 6);
        var bobReport = await GetMonthAsync(bob, 2026, 6);

        Assert.Equal(100m, aliceReport.TotalAmount);
        Assert.Equal(7m, bobReport.TotalAmount);
    }

    [Fact]
    public async Task Monthly_ForAnEmptyMonth_ReturnsZeros()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var report = await GetMonthAsync(client, 2026, 8);

        Assert.Equal(0m, report.TotalAmount);
        Assert.Empty(report.Expenses);
        Assert.Empty(report.CategoryBreakdown);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?year=2026")]
    [InlineData("?year=2026&month=13")]
    [InlineData("?year=2026&month=0")]
    [InlineData("?year=1850&month=5")]
    public async Task Monthly_WithInvalidParameters_ReturnsBadRequest(string queryString)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"/api/expenses/monthly{queryString}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
