using System.Globalization;
using System.Text;
using ExpenseTracker.Application.Expenses;

namespace ExpenseTracker.Infrastructure.Exports;

public static class CsvExpenseWriter
{
    public static readonly string[] Headers =
        ["Date", "Title", "Category", "Amount", "Payment method", "Description", "Notes", "Created (UTC)", "Updated (UTC)"];

    // UTF-8 with a byte-order mark: without it Excel misreads accented characters in a double-clicked CSV.
    public static byte[] Write(IReadOnlyList<ExpenseDto> expenses)
    {
        var text = new StringBuilder();
        AppendLine(text, Headers);

        foreach (var e in expenses)
        {
            AppendLine(text,
            [
                e.ExpenseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Escape(e.Title),
                Escape(e.CategoryName),
                e.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                e.PaymentMethod.ToString(),
                Escape(e.Description),
                Escape(e.Notes),
                e.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                e.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            ]);
        }

        return [.. new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    private static void AppendLine(StringBuilder text, IEnumerable<string> fields) =>
        text.Append(string.Join(',', fields.Select(Quote))).Append("\r\n");

    // Spreadsheet programs run a cell as a FORMULA when it starts with = + - @ (or tab / carriage return).
    // Titles and notes are typed by users, so a malicious value such as =HYPERLINK(...) would execute when the file is opened.
    // A leading apostrophe makes the program treat the cell as plain text.
    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
    }

    // RFC 4180: wrap a field in quotes when it contains a comma, quote, or line break, and double any quotes inside.
    public static string Quote(string field) =>
        field.AsSpan().IndexOfAny(",\"\r\n") >= 0 || field.StartsWith(' ') || field.EndsWith(' ')
            ? "\"" + field.Replace("\"", "\"\"") + "\""
            : field;
}
