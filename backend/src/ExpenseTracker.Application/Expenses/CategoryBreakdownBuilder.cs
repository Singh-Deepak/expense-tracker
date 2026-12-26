namespace ExpenseTracker.Application.Expenses;

// Totals per category for a set of expenses: used by the monthly report and by the Excel export's second sheet.
public static class CategoryBreakdownBuilder
{
    public static List<CategoryBreakdownItem> Build(IReadOnlyList<ExpenseDto> expenses)
    {
        var grandTotal = expenses.Sum(e => e.Amount);

        return expenses
            .GroupBy(e => new { e.CategoryId, e.CategoryName })
            .Select(g =>
            {
                var total = g.Sum(e => e.Amount);
                var percentage = grandTotal == 0 ? 0 : Math.Round(total / grandTotal * 100, 1);
                return new CategoryBreakdownItem(g.Key.CategoryId, g.Key.CategoryName, total, g.Count(), percentage);
            })
            .OrderByDescending(c => c.Total)
            .ThenBy(c => c.CategoryName)
            .ToList();
    }
}
