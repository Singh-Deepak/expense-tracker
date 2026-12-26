using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Entities;

namespace ExpenseTracker.Infrastructure.Expenses;

// The one place that turns an ExpenseFilter into a database query, used by the paged list and the export.
internal static class ExpenseFilterExtensions
{
    public static IQueryable<Expense> ApplyFilter(this IQueryable<Expense> expenses, ExpenseFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLower();
            expenses = expenses.Where(e => e.Title.ToLower().Contains(term));
        }
        if (filter.CategoryId is { } categoryId)
            expenses = expenses.Where(e => e.CategoryId == categoryId);
        if (filter.DateFrom is { } from)
            expenses = expenses.Where(e => e.ExpenseDate >= from);
        if (filter.DateTo is { } to)
            expenses = expenses.Where(e => e.ExpenseDate <= to);

        return expenses;
    }

    public static IQueryable<Expense> ApplySort(this IQueryable<Expense> expenses, ExpenseFilter filter)
    {
        var ascending = filter.SortDirection == ExpenseSort.Ascending;

        IOrderedQueryable<Expense> ordered = filter.SortBy == ExpenseSort.Amount
            ? (ascending ? expenses.OrderBy(e => e.Amount) : expenses.OrderByDescending(e => e.Amount))
            : (ascending ? expenses.OrderBy(e => e.ExpenseDate) : expenses.OrderByDescending(e => e.ExpenseDate));

        // Tie-breakers keep page boundaries (and export order) stable when many rows share the same date or amount.
        return ordered.ThenByDescending(e => e.CreatedAt).ThenBy(e => e.ExpenseId);
    }
}
