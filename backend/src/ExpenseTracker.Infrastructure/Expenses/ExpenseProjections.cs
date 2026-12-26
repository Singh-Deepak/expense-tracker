using System.Linq.Expressions;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Entities;

namespace ExpenseTracker.Infrastructure.Expenses;

internal static class ExpenseProjections
{
    // A query projection: EF turns this into a SELECT of just these columns (plus the category name).
    public static readonly Expression<Func<Expense, ExpenseDto>> ToDto = e => new ExpenseDto(
        e.ExpenseId, e.Title, e.Description, e.Amount, e.CategoryId, e.Category.Name,
        e.ExpenseDate, e.PaymentMethod, e.Notes, e.CreatedAt, e.UpdatedAt);
}
