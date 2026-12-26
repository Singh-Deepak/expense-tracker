namespace ExpenseTracker.Application.Expenses;

public class MonthlyQuery
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int? CategoryId { get; set; }
}

public record CategoryBreakdownItem(int CategoryId, string CategoryName, decimal Total, int Count, decimal Percentage);

public record DailyBreakdownItem(DateOnly Date, decimal Total, int Count);

// TotalAmount, ExpenseCount, DailyBreakdown and Expenses follow the category filter.
// CategoryBreakdown always covers the whole month, so the UI can show every category and let the user switch.
public record MonthlyExpensesDto(
    int Year,
    int Month,
    int? CategoryId,
    decimal TotalAmount,
    int ExpenseCount,
    IReadOnlyList<CategoryBreakdownItem> CategoryBreakdown,
    IReadOnlyList<DailyBreakdownItem> DailyBreakdown,
    IReadOnlyList<ExpenseDto> Expenses);
