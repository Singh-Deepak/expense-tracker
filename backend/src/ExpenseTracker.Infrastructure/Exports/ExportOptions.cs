namespace ExpenseTracker.Infrastructure.Exports;

public class ExportOptions
{
    public const string SectionName = "Export";

    // Protects the server's memory and time: a larger result must be narrowed with filters first.
    public int MaxRows { get; set; } = 50_000;
}
