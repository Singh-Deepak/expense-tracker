using ExpenseTracker.Application.Auth;
using ExpenseTracker.Application.Common;
using ExpenseTracker.Infrastructure.Expenses;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace ExpenseTracker.Infrastructure.Identity;

public class AuthService(UserManager<ApplicationUser> userManager, IJwtTokenService tokenService, AppDbContext db, LoginTimingGuard timingGuard) : IAuthService
{
    private const string InvalidCredentials = "Invalid email or password.";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();

        if (await userManager.FindByEmailAsync(email) is not null)
            throw new ConflictException("An account with this email already exists.");

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            // Covers the race where two requests register the same email at the same time.
            if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
                throw new ConflictException("An account with this email already exists.");

            throw new AppValidationException(result.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }

        // Every new account starts with its own copy of the default categories.
        db.Categories.AddRange(CategoryService.CreateDefaults(user.Id));
        await db.SaveChangesAsync(cancellationToken);

        return BuildResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());

        // The same message for "no such user" and "wrong password" avoids revealing which emails exist,
        // and the dummy check keeps the response time the same too.
        if (user is null)
        {
            timingGuard.SimulatePasswordCheck(request.Password);
            throw new UnauthorizedException(InvalidCredentials);
        }

        if (await userManager.IsLockedOutAsync(user))
            throw new UnauthorizedException("Too many failed attempts. Please try again later.");

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            throw new UnauthorizedException(InvalidCredentials);
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return BuildResponse(user);
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User not found.");

        return ToProfile(user);
    }

    private AuthResponse BuildResponse(ApplicationUser user)
    {
        var (token, expiresAtUtc) = tokenService.CreateToken(user);
        return new AuthResponse(token, expiresAtUtc, ToProfile(user));
    }

    private static UserProfileDto ToProfile(ApplicationUser user) =>
        new(user.Id, user.FullName, user.Email!, user.CreatedAt);
}
