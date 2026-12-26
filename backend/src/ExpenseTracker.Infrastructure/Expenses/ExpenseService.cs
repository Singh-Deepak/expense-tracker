using ExpenseTracker.Application.Common;
using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Entities;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Expenses;

public class ExpenseService(AppDbContext db, ICurrentUser currentUser) : IExpenseService
{
    public async Task<PagedResult<ExpenseDto>> GetPagedAsync(ExpenseQuery query, CancellationToken cancellationToken = default)
    {
        var expenses = OwnedBy(currentUser.UserId).AsNoTracking().ApplyFilter(query);

        var totalCount = await expenses.CountAsync(cancellationToken);

        var items = await expenses.ApplySort(query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(ExpenseProjections.ToDto)
            .ToListAsync(cancellationToken);

        return new PagedResult<ExpenseDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<MonthlyExpensesDto> GetMonthlyAsync(MonthlyQuery query, CancellationToken cancellationToken = default)
    {
        var (start, endExclusive) = MonthlyReportBuilder.GetRange(query.Year, query.Month);

        // One query for the whole month; the report builder derives totals, breakdowns and the category filter from it.
        var monthExpenses = await OwnedBy(currentUser.UserId).AsNoTracking()
            .Where(e => e.ExpenseDate >= start && e.ExpenseDate < endExclusive)
            .Select(ExpenseProjections.ToDto)
            .ToListAsync(cancellationToken);

        return MonthlyReportBuilder.Build(query.Year, query.Month, query.CategoryId, monthExpenses);
    }

    public async Task<ExpenseDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var expense = await OwnedBy(currentUser.UserId).AsNoTracking()
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.ExpenseId == id, cancellationToken)
            ?? throw ExpenseNotFound();

        return ToDto(expense);
    }

    public async Task<ExpenseDto> CreateAsync(ExpenseRequest request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        await EnsureCategoryAvailableAsync(request.CategoryId, userId, cancellationToken);

        var now = DateTime.UtcNow;
        var expense = new Expense
        {
            ExpenseId = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = now,
            UpdatedAt = now
        };
        Apply(expense, request);

        db.Expenses.Add(expense);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(expense.ExpenseId, cancellationToken);
    }

    public async Task<ExpenseDto> UpdateAsync(Guid id, ExpenseRequest request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        var expense = await OwnedBy(userId).FirstOrDefaultAsync(e => e.ExpenseId == id, cancellationToken)
            ?? throw ExpenseNotFound();

        await EnsureCategoryAvailableAsync(request.CategoryId, userId, cancellationToken);

        Apply(expense, request);
        expense.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var expense = await OwnedBy(currentUser.UserId).FirstOrDefaultAsync(e => e.ExpenseId == id, cancellationToken)
            ?? throw ExpenseNotFound();

        db.Expenses.Remove(expense);
        await db.SaveChangesAsync(cancellationToken);
    }

    // The single entry point for reading expenses: nothing queries db.Expenses without the owner filter.
    private IQueryable<Expense> OwnedBy(Guid userId) => db.Expenses.Where(e => e.UserId == userId);

    private async Task EnsureCategoryAvailableAsync(int categoryId, Guid userId, CancellationToken cancellationToken)
    {
        // Only the user's own categories are valid: an id from another account is rejected like an unknown one.
        var exists = await db.Categories.AnyAsync(c => c.Id == categoryId && c.UserId == userId, cancellationToken);

        if (!exists)
            throw new AppValidationException(new Dictionary<string, string[]> { ["categoryId"] = ["Category does not exist."] });
    }

    private static void Apply(Expense expense, ExpenseRequest request)
    {
        expense.Title = request.Title.Trim();
        expense.Description = NullIfBlank(request.Description);
        expense.Amount = request.Amount;
        expense.CategoryId = request.CategoryId;
        expense.ExpenseDate = request.ExpenseDate;
        expense.PaymentMethod = request.PaymentMethod;
        expense.Notes = NullIfBlank(request.Notes);
    }

    private static ExpenseDto ToDto(Expense e) => new(e.ExpenseId, e.Title, e.Description, e.Amount, e.CategoryId,
        e.Category.Name, e.ExpenseDate, e.PaymentMethod, e.Notes, e.CreatedAt, e.UpdatedAt);

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // The same error for "does not exist" and "belongs to someone else", so ids cannot be probed.
    private static NotFoundException ExpenseNotFound() => new("Expense not found.");
}
