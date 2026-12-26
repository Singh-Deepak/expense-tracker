using ExpenseTracker.Application.Expenses;

namespace ExpenseTracker.Application.Expenses;

// The same filters as the list, minus paging, plus the file format.
public class ExpenseExportQuery : ExpenseFilter
{
    public const string Xlsx = "xlsx";
    public const string Csv = "csv";

    public string Format { get; set; } = Xlsx;

    public bool IsCsv => string.Equals(Format, Csv, StringComparison.OrdinalIgnoreCase);
}

public record ExportFile(byte[] Content, string ContentType, string FileName, int RowCount);

// Always exports the authenticated user's own expenses.
public interface IExpenseExportService
{
    Task<ExportFile> ExportAsync(ExpenseExportQuery query, CancellationToken cancellationToken = default);
}
