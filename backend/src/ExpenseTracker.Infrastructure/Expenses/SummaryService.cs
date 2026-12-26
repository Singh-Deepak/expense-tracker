using ExpenseTracker.Application.Common;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Application.Summary;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Expenses;

public class SummaryService(AppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider) : ISummaryService
{
    public async Task<MonthlySummaryDto> GetMonthlyAsync(MonthSummaryQuery query, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        var (start, endExclusive) = MonthlyReportBuilder.GetRange(query.Year, query.Month);

        var monthExpenses = await db.Expenses.AsNoTracking()
            .Where(e => e.UserId == userId && e.ExpenseDate >= start && e.ExpenseDate < endExclusive)
            .Select(ExpenseProjections.ToDto)
            .ToListAsync(cancellationToken);

        return SummaryBuilder.BuildMonthly(query.Year, query.Month, Today(), monthExpenses);
    }

    public async Task<YearlySummaryDto> GetYearlyAsync(YearSummaryQuery query, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        var start = new DateOnly(query.Year, 1, 1);
        var endExclusive = start.AddYears(1);

        var yearExpenses = db.Expenses.AsNoTracking()
            .Where(e => e.UserId == userId && e.ExpenseDate >= start && e.ExpenseDate < endExclusive);

        // The database does the grouping and summing, so only 12 + (number of categories) rows come back.
        var months = await yearExpenses
            .GroupBy(e => e.ExpenseDate.Month)
            .Select(g => new MonthAggregate(g.Key, g.Sum(e => e.Amount), g.Count()))
            .ToListAsync(cancellationToken);

        var categories = await yearExpenses
            .GroupBy(e => new { e.CategoryId, CategoryName = e.Category.Name })
            .Select(g => new CategoryAggregate(g.Key.CategoryId, g.Key.CategoryName, g.Sum(e => e.Amount), g.Count()))
            .ToListAsync(cancellationToken);

        return SummaryBuilder.BuildYearly(query.Year, months, categories);
    }

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
}
