namespace ExpenseTracker.Application.Auth;

public record RegisterRequest(string FullName, string Email, string Password);

public record LoginRequest(string Email, string Password);

public record UserProfileDto(Guid Id, string FullName, string Email, DateTime CreatedAt);

public record AuthResponse(string Token, DateTime ExpiresAtUtc, UserProfileDto User);
