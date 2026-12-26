namespace ExpenseTracker.Application.Expenses;

// Pure calculation (no database, no clock) so every rule can be unit-tested directly.
public static class MonthlyReportBuilder
{
    // Half-open range [start, end): the first day of the month up to, but not including, the first day of the next.
    // Using "< next month" avoids any "last day of the month" arithmetic.
    public static (DateOnly Start, DateOnly EndExclusive) GetRange(int year, int month)
    {
        var start = new DateOnly(year, month, 1);
        return (start, start.AddMonths(1));
    }

    // monthExpenses must already be limited to the month (and to one user).
    public static MonthlyExpensesDto Build(int year, int month, int? categoryId, IReadOnlyList<ExpenseDto> monthExpenses)
    {
        var categoryBreakdown = CategoryBreakdownBuilder.Build(monthExpenses);

        var filtered = categoryId is { } id
            ? monthExpenses.Where(e => e.CategoryId == id).ToList()
            : monthExpenses.ToList();

        var totalsByDay = filtered
            .GroupBy(e => e.ExpenseDate)
            .ToDictionary(g => g.Key, g => (Total: g.Sum(e => e.Amount), Count: g.Count()));

        // One entry for every day of the month (zero where nothing was spent), which is what a chart needs.
        var (start, endExclusive) = GetRange(year, month);
        var dailyBreakdown = Enumerable.Range(0, endExclusive.DayNumber - start.DayNumber)
            .Select(offset => start.AddDays(offset))
            .Select(day => totalsByDay.TryGetValue(day, out var t)
                ? new DailyBreakdownItem(day, t.Total, t.Count)
                : new DailyBreakdownItem(day, 0, 0))
            .ToList();

        var expenses = filtered
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.CreatedAt)
            .ToList();

        return new MonthlyExpensesDto(year, month, categoryId, filtered.Sum(e => e.Amount), filtered.Count,
            categoryBreakdown, dailyBreakdown, expenses);
    }
}
