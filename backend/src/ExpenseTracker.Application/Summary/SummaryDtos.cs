using ExpenseTracker.Application.Expenses;

namespace ExpenseTracker.Application.Summary;

public class MonthSummaryQuery
{
    public int Year { get; set; }
    public int Month { get; set; }
}

public class YearSummaryQuery
{
    public int Year { get; set; }
}

public record MonthTotalItem(int Month, decimal Total, int Count);

// DaysCounted is the number of days the average is based on: the whole month for past months,
// the days elapsed so far for the current month, and 0 for a month that has not started.
public record MonthlySummaryDto(
    int Year,
    int Month,
    decimal TotalAmount,
    int TransactionCount,
    CategoryBreakdownItem? HighestCategory,
    decimal AverageDailySpending,
    int DaysCounted,
    IReadOnlyList<CategoryBreakdownItem> CategoryBreakdown,
    IReadOnlyList<DailyBreakdownItem> DailyBreakdown,
    IReadOnlyList<ExpenseDto> RecentTransactions);

// Highest/lowest month and the average only consider "active" months (months with at least one expense),
// so a user who started tracking in October is not penalised for January to September.
public record YearlySummaryDto(
    int Year,
    decimal TotalAmount,
    int TransactionCount,
    MonthTotalItem? HighestMonth,
    MonthTotalItem? LowestMonth,
    decimal AverageMonthlyAmount,
    int ActiveMonths,
    IReadOnlyList<MonthTotalItem> MonthlyBreakdown,
    IReadOnlyList<CategoryBreakdownItem> CategoryBreakdown);

// Database-side aggregates that feed the yearly builder.
public record MonthAggregate(int Month, decimal Total, int Count);

public record CategoryAggregate(int CategoryId, string CategoryName, decimal Total, int Count);
