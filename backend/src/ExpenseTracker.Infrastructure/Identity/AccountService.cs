using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Common;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace ExpenseTracker.Infrastructure.Identity;

public class AccountService(AppDbContext db, UserManager<ApplicationUser> userManager, IMemoryCache cache, ILogger<AccountService> logger) : IAccountService
{
    // A deleted account's token stops working within this time even on another server instance.
    private static readonly TimeSpan ExistenceCacheTime = TimeSpan.FromSeconds(30);

    public async Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Account not found.");

        // The retrying execution strategy requires the whole unit of work to be re-runnable as one block.
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            // The in-memory test database has no transactions; PostgreSQL does, and this must be all-or-nothing.
            await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(cancellationToken) : null;

            // Expenses first: they reference categories with RESTRICT, so categories cannot go before them.
            await DeleteOwnedAsync(db.Expenses.Where(e => e.UserId == userId), cancellationToken);
            await DeleteOwnedAsync(db.Categories.Where(c => c.UserId == userId), cancellationToken);

            // Identity removes the user row; its claims/logins/tokens go with it through the database cascade.
            var result = await userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException("Deleting the account failed: " + string.Join("; ", result.Errors.Select(e => e.Code)));
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        });

        cache.Remove(CacheKey(userId));
        logger.LogInformation("Account {UserId} and all its data were deleted.", userId);
    }

    public async Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await cache.GetOrCreateAsync(CacheKey(userId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = ExistenceCacheTime;
            return await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId, cancellationToken);
        });

    private async Task DeleteOwnedAsync<T>(IQueryable<T> rows, CancellationToken cancellationToken) where T : class
    {
        if (db.Database.IsRelational())
        {
            await rows.ExecuteDeleteAsync(cancellationToken); // one DELETE statement, no rows loaded
            return;
        }

        db.RemoveRange(await rows.ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string CacheKey(Guid userId) => $"user-exists:{userId}";
}
