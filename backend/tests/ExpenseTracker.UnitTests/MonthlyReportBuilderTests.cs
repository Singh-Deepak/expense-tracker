using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;

namespace ExpenseTracker.UnitTests;

public class MonthlyReportBuilderTests
{
    private static ExpenseDto Expense(string date, decimal amount, int categoryId = 1, string category = "Food", string title = "x") =>
        new(Guid.NewGuid(), title, null, amount, categoryId, category, DateOnly.Parse(date),
            PaymentMethod.Cash, null, DateTime.UtcNow, DateTime.UtcNow);

    [Theory]
    [InlineData(2026, 2, "2026-02-01", "2026-03-01")]
    [InlineData(2024, 2, "2024-02-01", "2024-03-01")] // leap year
    [InlineData(2026, 12, "2026-12-01", "2027-01-01")] // year rollover
    [InlineData(2026, 1, "2026-01-01", "2026-02-01")]
    public void GetRange_IsHalfOpen(int year, int month, string start, string endExclusive)
    {
        var range = MonthlyReportBuilder.GetRange(year, month);

        Assert.Equal(DateOnly.Parse(start), range.Start);
        Assert.Equal(DateOnly.Parse(endExclusive), range.EndExclusive);
    }

    [Theory]
    [InlineData(2026, 2, 28)]
    [InlineData(2024, 2, 29)]
    [InlineData(2026, 4, 30)]
    [InlineData(2026, 12, 31)]
    public void Daily_HasOneEntryForEveryDayOfTheMonth(int year, int month, int days)
    {
        var report = MonthlyReportBuilder.Build(year, month, null, []);

        Assert.Equal(days, report.DailyBreakdown.Count);
        Assert.Equal(new DateOnly(year, month, 1), report.DailyBreakdown[0].Date);
        Assert.Equal(new DateOnly(year, month, days), report.DailyBreakdown[^1].Date);
    }

    [Fact]
    public void EmptyMonth_HasZeroTotalsAndNoBreakdown()
    {
        var report = MonthlyReportBuilder.Build(2026, 3, null, []);

        Assert.Equal(0, report.TotalAmount);
        Assert.Equal(0, report.ExpenseCount);
        Assert.Empty(report.CategoryBreakdown);
        Assert.Empty(report.Expenses);
        Assert.All(report.DailyBreakdown, d => Assert.Equal(0, d.Total));
    }

    [Fact]
    public void Totals_SumAmountsExactly()
    {
        var report = MonthlyReportBuilder.Build(2026, 3, null,
            [Expense("2026-03-01", 0.10m), Expense("2026-03-02", 0.20m), Expense("2026-03-31", 10.05m)]);

        Assert.Equal(10.35m, report.TotalAmount);
        Assert.Equal(3, report.ExpenseCount);
    }

    [Fact]
    public void CategoryBreakdown_IsSortedByTotalWithPercentages()
    {
        var report = MonthlyReportBuilder.Build(2026, 3, null,
        [
            Expense("2026-03-01", 25m, 1, "Food"),
            Expense("2026-03-02", 25m, 1, "Food"),
            Expense("2026-03-03", 100m, 9, "Travel"),
            Expense("2026-03-04", 50m, 2, "Transportation")
        ]);

        Assert.Equal(["Travel", "Food", "Transportation"], report.CategoryBreakdown.Select(c => c.CategoryName));
        Assert.Equal(new[] { 50m, 25m, 25m }, report.CategoryBreakdown.Select(c => c.Percentage));
        Assert.Equal(2, report.CategoryBreakdown.Single(c => c.CategoryName == "Food").Count);
    }

    [Fact]
    public void Daily_GroupsMultipleExpensesOnTheSameDay()
    {
        var report = MonthlyReportBuilder.Build(2026, 3, null,
            [Expense("2026-03-05", 10m), Expense("2026-03-05", 15m), Expense("2026-03-06", 1m)]);

        var day5 = report.DailyBreakdown.Single(d => d.Date == new DateOnly(2026, 3, 5));
        Assert.Equal(25m, day5.Total);
        Assert.Equal(2, day5.Count);
    }

    [Fact]
    public void CategoryFilter_NarrowsTotalsDailyAndListButNotTheCategoryBreakdown()
    {
        var report = MonthlyReportBuilder.Build(2026, 3, categoryId: 9,
        [
            Expense("2026-03-01", 40m, 1, "Food"),
            Expense("2026-03-02", 60m, 9, "Travel")
        ]);

        Assert.Equal(60m, report.TotalAmount);
        Assert.Equal(1, report.ExpenseCount);
        Assert.Single(report.Expenses);
        Assert.Equal(0m, report.DailyBreakdown.Single(d => d.Date == new DateOnly(2026, 3, 1)).Total);
        Assert.Equal(2, report.CategoryBreakdown.Count);
        Assert.Equal(40m, report.CategoryBreakdown.Single(c => c.CategoryId == 1).Percentage);
    }

    [Fact]
    public void Expenses_AreListedNewestDateFirst()
    {
        var report = MonthlyReportBuilder.Build(2026, 3, null,
            [Expense("2026-03-02", 1m, title: "b"), Expense("2026-03-20", 1m, title: "a"), Expense("2026-03-10", 1m, title: "c")]);

        Assert.Equal(["a", "c", "b"], report.Expenses.Select(e => e.Title));
    }

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(1999, 5)]
    [InlineData(2101, 5)]
    public void Validator_RejectsInvalidMonthOrYear(int year, int month) =>
        Assert.False(new MonthlyQueryValidator().Validate(new MonthlyQuery { Year = year, Month = month }).IsValid);

    [Fact]
    public void Validator_AcceptsValidMonth() =>
        Assert.True(new MonthlyQueryValidator().Validate(new MonthlyQuery { Year = 2026, Month = 12, CategoryId = 3 }).IsValid);
}
