using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Infrastructure.Identity;

// When someone logs in with an unknown email there is no password hash to check, so the request would finish
// much faster than one for a real account, and the difference reveals which emails are registered.
// This does a throwaway hash check with the same cost, so both paths take about the same time.
public class LoginTimingGuard
{
    private readonly PasswordHasher<ApplicationUser> _hasher;
    private readonly Lazy<string> _dummyHash;

    public LoginTimingGuard(IOptions<PasswordHasherOptions> options)
    {
        _hasher = new PasswordHasher<ApplicationUser>(options);
        _dummyHash = new Lazy<string>(() => _hasher.HashPassword(new ApplicationUser(), Guid.NewGuid().ToString("N")));
    }

    public void SimulatePasswordCheck(string password) =>
        _hasher.VerifyHashedPassword(new ApplicationUser(), _dummyHash.Value, password);
}
