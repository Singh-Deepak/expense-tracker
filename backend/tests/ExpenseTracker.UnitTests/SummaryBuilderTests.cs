using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Application.Summary;
using ExpenseTracker.Domain.Enums;

namespace ExpenseTracker.UnitTests;

public class SummaryBuilderTests
{
    private static ExpenseDto Expense(string date, decimal amount, int categoryId = 1, string category = "Food", string title = "x") =>
        new(Guid.NewGuid(), title, null, amount, categoryId, category, DateOnly.Parse(date),
            PaymentMethod.Cash, null, DateTime.UtcNow, DateTime.UtcNow);

    private static readonly DateOnly Today = new(2026, 12, 10);

    // ---------- Monthly ----------

    [Fact]
    public void Monthly_ForAPastMonth_AveragesOverEveryDayOfTheMonth()
    {
        var summary = SummaryBuilder.BuildMonthly(2026, 3, Today, [Expense("2026-03-05", 310m)]);

        Assert.Equal(31, summary.DaysCounted);
        Assert.Equal(10m, summary.AverageDailySpending);
    }

    [Fact]
    public void Monthly_ForTheCurrentMonth_AveragesOverDaysElapsedSoFar()
    {
        var summary = SummaryBuilder.BuildMonthly(2026, 12, Today, [Expense("2026-12-02", 100m)]);

        Assert.Equal(10, summary.DaysCounted);
        Assert.Equal(10m, summary.AverageDailySpending);
    }

    [Fact]
    public void Monthly_ForTheCurrentMonth_IgnoresFutureDatedExpensesInTheAverage()
    {
        var summary = SummaryBuilder.BuildMonthly(2026, 12, Today,
            [Expense("2026-12-02", 100m), Expense("2026-12-28", 9000m)]);

        Assert.Equal(9100m, summary.TotalAmount);
        Assert.Equal(10m, summary.AverageDailySpending);
    }

    [Fact]
    public void Monthly_ForAFutureMonth_HasZeroAverage()
    {
        var summary = SummaryBuilder.BuildMonthly(2027, 2, Today, [Expense("2027-02-10", 500m)]);

        Assert.Equal(0, summary.DaysCounted);
        Assert.Equal(0m, summary.AverageDailySpending);
    }

    [Fact]
    public void Monthly_OnTheFirstOfTheMonth_CountsOneDay()
    {
        var summary = SummaryBuilder.BuildMonthly(2026, 12, new DateOnly(2026, 12, 1), [Expense("2026-12-01", 42m)]);

        Assert.Equal(1, summary.DaysCounted);
        Assert.Equal(42m, summary.AverageDailySpending);
    }

    [Fact]
    public void Monthly_ReportsHighestCategoryTotalsAndCounts()
    {
        var summary = SummaryBuilder.BuildMonthly(2026, 3, Today,
        [
            Expense("2026-03-01", 40m, 1, "Food"),
            Expense("2026-03-02", 60m, 9, "Travel"),
            Expense("2026-03-03", 10m, 1, "Food")
        ]);

        Assert.Equal("Travel", summary.HighestCategory!.CategoryName);
        Assert.Equal(110m, summary.TotalAmount);
        Assert.Equal(3, summary.TransactionCount);
        Assert.Equal(31, summary.DailyBreakdown.Count);
    }

    [Fact]
    public void Monthly_RecentTransactions_AreTheFiveNewestFirst()
    {
        var expenses = Enumerable.Range(1, 8).Select(d => Expense($"2026-03-{d:00}", d, title: $"d{d}")).ToList();

        var summary = SummaryBuilder.BuildMonthly(2026, 3, Today, expenses);

        Assert.Equal(["d8", "d7", "d6", "d5", "d4"], summary.RecentTransactions.Select(e => e.Title));
    }

    [Fact]
    public void Monthly_ForAnEmptyMonth_HasNoHighestCategoryAndZeroTotals()
    {
        var summary = SummaryBuilder.BuildMonthly(2026, 3, Today, []);

        Assert.Null(summary.HighestCategory);
        Assert.Equal(0m, summary.TotalAmount);
        Assert.Equal(0m, summary.AverageDailySpending);
        Assert.Empty(summary.RecentTransactions);
    }

    // ---------- Yearly ----------

    private static IReadOnlyList<MonthAggregate> Months(params (int Month, decimal Total, int Count)[] items) =>
        items.Select(i => new MonthAggregate(i.Month, i.Total, i.Count)).ToList();

    [Fact]
    public void Yearly_AlwaysReturnsTwelveMonths_WithZerosWhereNothingWasSpent()
    {
        var summary = SummaryBuilder.BuildYearly(2026, Months((3, 100m, 2)), []);

        Assert.Equal(12, summary.MonthlyBreakdown.Count);
        Assert.Equal(Enumerable.Range(1, 12), summary.MonthlyBreakdown.Select(m => m.Month));
        Assert.Equal(100m, summary.MonthlyBreakdown[2].Total);
        Assert.Equal(0m, summary.MonthlyBreakdown[0].Total);
    }

    [Fact]
    public void Yearly_FindsHighestLowestAndAverageAcrossActiveMonthsOnly()
    {
        var summary = SummaryBuilder.BuildYearly(2026,
            Months((10, 300m, 3), (11, 100m, 1), (12, 200m, 2)), []);

        Assert.Equal(10, summary.HighestMonth!.Month);
        Assert.Equal(11, summary.LowestMonth!.Month);
        Assert.Equal(3, summary.ActiveMonths);
        Assert.Equal(200m, summary.AverageMonthlyAmount);
        Assert.Equal(600m, summary.TotalAmount);
        Assert.Equal(6, summary.TransactionCount);
    }

    [Fact]
    public void Yearly_OnTies_PicksTheEarliestMonth()
    {
        var summary = SummaryBuilder.BuildYearly(2026, Months((5, 100m, 1), (2, 100m, 1)), []);

        Assert.Equal(2, summary.HighestMonth!.Month);
        Assert.Equal(2, summary.LowestMonth!.Month);
    }

    [Fact]
    public void Yearly_ForAnEmptyYear_HasNoHighestOrLowestAndZeroAverage()
    {
        var summary = SummaryBuilder.BuildYearly(2026, [], []);

        Assert.Null(summary.HighestMonth);
        Assert.Null(summary.LowestMonth);
        Assert.Equal(0m, summary.AverageMonthlyAmount);
        Assert.Equal(0, summary.ActiveMonths);
        Assert.Empty(summary.CategoryBreakdown);
    }

    [Fact]
    public void Yearly_CategoryBreakdown_IsSortedWithPercentagesOfTheYear()
    {
        var summary = SummaryBuilder.BuildYearly(2026,
            Months((1, 200m, 3)),
            [new CategoryAggregate(1, "Food", 50m, 2), new CategoryAggregate(9, "Travel", 150m, 1)]);

        Assert.Equal(["Travel", "Food"], summary.CategoryBreakdown.Select(c => c.CategoryName));
        Assert.Equal(75m, summary.CategoryBreakdown[0].Percentage);
        Assert.Equal(25m, summary.CategoryBreakdown[1].Percentage);
    }

    // ---------- Validation ----------

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void YearValidator_RejectsOutOfRangeYears(int year) =>
        Assert.False(new YearSummaryQueryValidator().Validate(new YearSummaryQuery { Year = year }).IsValid);

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(0, 5)]
    public void MonthValidator_RejectsInvalidValues(int year, int month) =>
        Assert.False(new MonthSummaryQueryValidator().Validate(new MonthSummaryQuery { Year = year, Month = month }).IsValid);
}
