using ExpenseTracker.Application.Common;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Entities;
using ExpenseTracker.Infrastructure.Expenses;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Infrastructure.Exports;

public class ExpenseExportService(AppDbContext db, ICurrentUser currentUser, IOptions<ExportOptions> options, TimeProvider timeProvider) : IExpenseExportService
{
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string CsvContentType = "text/csv; charset=utf-8";

    public async Task<ExportFile> ExportAsync(ExpenseExportQuery query, CancellationToken cancellationToken = default)
    {
        // The same owner filter, search, category, dates and sort as the list, so the file matches the screen.
        var userId = currentUser.UserId;
        var expenses = db.Expenses.Where(e => e.UserId == userId).AsNoTracking().ApplyFilter(query);

        var maxRows = options.Value.MaxRows;
        if (await expenses.CountAsync(cancellationToken) > maxRows)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["filters"] = [$"Too many expenses to export at once (the limit is {maxRows:N0}). Narrow the date range or add a filter."]
            });
        }

        var rows = await expenses.ApplySort(query).Select(ExpenseProjections.ToDto).ToListAsync(cancellationToken);

        var date = timeProvider.GetUtcNow().ToString("yyyyMMdd");
        return query.IsCsv
            ? new ExportFile(CsvExpenseWriter.Write(rows), CsvContentType, $"expenses-{date}.csv", rows.Count)
            : new ExportFile(XlsxExpenseWriter.Write(rows), XlsxContentType, $"expenses-{date}.xlsx", rows.Count);
    }
}
