using ExpenseTracker.Application.Common;

namespace ExpenseTracker.API.Services;

public class CurrentUserService(IHttpContextAccessor accessor) : ICurrentUser
{
    // "sub" is the JWT subject claim; inbound claim mapping is disabled so the name is kept as-is.
    public Guid UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst("sub")?.Value, out var id)
            ? id
            : throw new UnauthorizedException("User is not authenticated.");
}
