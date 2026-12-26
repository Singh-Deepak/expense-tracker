namespace ExpenseTracker.Application.Common;

// Gives services the authenticated user's id without depending on HTTP. Used to enforce data isolation.
public interface ICurrentUser
{
    Guid UserId { get; }
}
