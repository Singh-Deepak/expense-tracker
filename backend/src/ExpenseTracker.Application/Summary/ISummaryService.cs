namespace ExpenseTracker.Application.Summary;

// Every summary is computed for the authenticated user only.
public interface ISummaryService
{
    Task<MonthlySummaryDto> GetMonthlyAsync(MonthSummaryQuery query, CancellationToken cancellationToken = default);
    Task<YearlySummaryDto> GetYearlyAsync(YearSummaryQuery query, CancellationToken cancellationToken = default);
}
