using ExpenseTracker.Application.Expenses;

namespace ExpenseTracker.Application.Summary;

// Pure calculations (no database, no clock): "today" is passed in, so every rule is unit-testable.
public static class SummaryBuilder
{
    public const int RecentTransactionCount = 5;

    // monthExpenses must already be limited to the month and to one user.
    public static MonthlySummaryDto BuildMonthly(int year, int month, DateOnly today, IReadOnlyList<ExpenseDto> monthExpenses)
    {
        var report = MonthlyReportBuilder.Build(year, month, null, monthExpenses);
        var (start, endExclusive) = MonthlyReportBuilder.GetRange(year, month);

        var daysInMonth = endExclusive.DayNumber - start.DayNumber;
        var daysCounted = today >= endExclusive ? daysInMonth
            : today < start ? 0
            : today.DayNumber - start.DayNumber + 1;

        // Only spending up to the counted days goes into the average, so future-dated expenses cannot inflate it.
        var countedEnd = start.AddDays(daysCounted);
        var spentInCountedDays = report.DailyBreakdown.Where(d => d.Date < countedEnd).Sum(d => d.Total);
        var average = daysCounted == 0 ? 0 : Math.Round(spentInCountedDays / daysCounted, 2);

        return new MonthlySummaryDto(
            year, month, report.TotalAmount, report.ExpenseCount,
            report.CategoryBreakdown.FirstOrDefault(),
            average, daysCounted,
            report.CategoryBreakdown,
            report.DailyBreakdown,
            report.Expenses.Take(RecentTransactionCount).ToList());
    }

    public static YearlySummaryDto BuildYearly(
        int year, IReadOnlyList<MonthAggregate> months, IReadOnlyList<CategoryAggregate> categories)
    {
        // Always 12 entries, zero where nothing was spent: a chart needs the empty months too.
        var monthlyBreakdown = Enumerable.Range(1, 12)
            .Select(m => months.FirstOrDefault(a => a.Month == m) is { } a
                ? new MonthTotalItem(m, a.Total, a.Count)
                : new MonthTotalItem(m, 0, 0))
            .ToList();

        var total = monthlyBreakdown.Sum(m => m.Total);
        var active = monthlyBreakdown.Where(m => m.Count > 0).ToList();

        // On ties the earliest month wins (OrderBy is stable).
        var highest = active.OrderByDescending(m => m.Total).FirstOrDefault();
        var lowest = active.OrderBy(m => m.Total).FirstOrDefault();
        var average = active.Count == 0 ? 0 : Math.Round(total / active.Count, 2);

        var categoryBreakdown = categories
            .Select(c => new CategoryBreakdownItem(c.CategoryId, c.CategoryName, c.Total, c.Count,
                total == 0 ? 0 : Math.Round(c.Total / total * 100, 1)))
            .OrderByDescending(c => c.Total)
            .ThenBy(c => c.CategoryName)
            .ToList();

        return new YearlySummaryDto(year, total, monthlyBreakdown.Sum(m => m.Count), highest, lowest, average,
            active.Count, monthlyBreakdown, categoryBreakdown);
    }
}
