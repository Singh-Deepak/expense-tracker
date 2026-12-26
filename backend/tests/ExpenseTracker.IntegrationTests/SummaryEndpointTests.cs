using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Application.Summary;
using ExpenseTracker.Domain.Enums;

namespace ExpenseTracker.IntegrationTests;

public class SummaryEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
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

    private static async Task<MonthlySummaryDto> MonthlyAsync(HttpClient client, int year, int month) =>
        (await client.GetFromJsonAsync<MonthlySummaryDto>($"/api/summary/monthly?year={year}&month={month}", Json))!;

    private static async Task<YearlySummaryDto> YearlyAsync(HttpClient client, int year) =>
        (await client.GetFromJsonAsync<YearlySummaryDto>($"/api/summary/yearly?year={year}", Json))!;

    [Theory]
    [InlineData("/api/summary/monthly?year=2026&month=3")]
    [InlineData("/api/summary/yearly?year=2026")]
    public async Task Summaries_WithoutToken_ReturnUnauthorized(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Monthly_ComputesFiguresFromTheUsersExpenses()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "2026-03-01", 310m, category: "Food");
        await AddAsync(client, "2026-03-15", 190m, category: "Travel");
        await AddAsync(client, "2026-04-01", 999m); // other month: must not count

        var summary = await MonthlyAsync(client, 2026, 3);

        Assert.Equal(500m, summary.TotalAmount);
        Assert.Equal(2, summary.TransactionCount);
        Assert.Equal("Food", summary.HighestCategory!.CategoryName);
        Assert.Equal(31, summary.DaysCounted);
        Assert.Equal(16.13m, summary.AverageDailySpending);
        Assert.Equal(["Travel", "Food"], summary.RecentTransactions.Select(e => e.CategoryName));
        Assert.Equal(31, summary.DailyBreakdown.Count);
    }

    [Fact]
    public async Task Monthly_ForAnEmptyMonth_ReturnsZerosAndNoHighestCategory()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var summary = await MonthlyAsync(client, 2026, 2);

        Assert.Equal(0m, summary.TotalAmount);
        Assert.Null(summary.HighestCategory);
        Assert.Empty(summary.RecentTransactions);
    }

    [Fact]
    public async Task Yearly_GroupsByMonthAndCategory_AndStaysInsideTheYear()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(client, "2025-12-31", 1000m); // previous year
        await AddAsync(client, "2026-01-01", 100m, category: "Food");
        await AddAsync(client, "2026-01-20", 50m, category: "Travel");
        await AddAsync(client, "2026-06-10", 300m, category: "Travel");
        await AddAsync(client, "2026-12-31", 25m, category: "Food");
        await AddAsync(client, "2027-01-01", 1000m); // next year

        var summary = await YearlyAsync(client, 2026);

        Assert.Equal(475m, summary.TotalAmount);
        Assert.Equal(4, summary.TransactionCount);
        Assert.Equal(12, summary.MonthlyBreakdown.Count);
        Assert.Equal(150m, summary.MonthlyBreakdown[0].Total);
        Assert.Equal(25m, summary.MonthlyBreakdown[11].Total);
        Assert.Equal(6, summary.HighestMonth!.Month);
        Assert.Equal(12, summary.LowestMonth!.Month);
        Assert.Equal(3, summary.ActiveMonths);
        Assert.Equal(158.33m, summary.AverageMonthlyAmount);
        Assert.Equal(["Travel", "Food"], summary.CategoryBreakdown.Select(c => c.CategoryName));
        Assert.Equal(73.7m, summary.CategoryBreakdown[0].Percentage);
    }

    [Fact]
    public async Task Yearly_ForAnEmptyYear_ReturnsTwelveZeroMonths()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var summary = await YearlyAsync(client, 2020);

        Assert.Equal(0m, summary.TotalAmount);
        Assert.Null(summary.HighestMonth);
        Assert.Equal(12, summary.MonthlyBreakdown.Count);
    }

    [Fact]
    public async Task Summaries_OnlyCountTheCallersExpenses()
    {
        var alice = await factory.CreateAuthenticatedClientAsync();
        var bob = await factory.CreateAuthenticatedClientAsync();
        await AddAsync(alice, "2026-05-10", 100m);
        await AddAsync(bob, "2026-05-10", 7m);

        Assert.Equal(100m, (await MonthlyAsync(alice, 2026, 5)).TotalAmount);
        Assert.Equal(7m, (await MonthlyAsync(bob, 2026, 5)).TotalAmount);
        Assert.Equal(100m, (await YearlyAsync(alice, 2026)).TotalAmount);
        Assert.Equal(7m, (await YearlyAsync(bob, 2026)).TotalAmount);
    }

    [Theory]
    [InlineData("/api/summary/monthly")]
    [InlineData("/api/summary/monthly?year=2026&month=13")]
    [InlineData("/api/summary/monthly?year=1900&month=1")]
    [InlineData("/api/summary/yearly")]
    [InlineData("/api/summary/yearly?year=3000")]
    public async Task Summaries_WithInvalidParameters_ReturnBadRequest(string url)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
