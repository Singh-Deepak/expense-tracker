namespace ExpenseTracker.Application.Auth;

public interface IAccountService
{
    // Permanently removes the user and everything they own (expenses, categories, login data).
    Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default);

    // Used on every request to refuse tokens of accounts that no longer exist. Cached briefly.
    Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default);
}
