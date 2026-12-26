namespace ExpenseTracker.Application.Expenses;

// Every operation is scoped to the authenticated user; other users' expenses behave as if they do not exist.
public interface IExpenseService
{
    Task<PagedResult<ExpenseDto>> GetPagedAsync(ExpenseQuery query, CancellationToken cancellationToken = default);
    Task<ExpenseDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<MonthlyExpensesDto> GetMonthlyAsync(MonthlyQuery query, CancellationToken cancellationToken = default);
    Task<ExpenseDto> CreateAsync(ExpenseRequest request, CancellationToken cancellationToken = default);
    Task<ExpenseDto> UpdateAsync(Guid id, ExpenseRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
