using ExpenseTracker.Application.Auth;

namespace ExpenseTracker.UnitTests;

public class AuthValidatorTests
{
    private readonly RegisterRequestValidator _register = new();
    private readonly LoginRequestValidator _login = new();

    [Fact]
    public void Register_WithValidData_IsValid() =>
        Assert.True(_register.Validate(new RegisterRequest("Jane Doe", "jane@example.com", "Passw0rdOk")).IsValid);

    [Theory]
    [InlineData("", "jane@example.com", "Passw0rdOk")]
    [InlineData("Jane", "not-an-email", "Passw0rdOk")]
    [InlineData("Jane", "jane@example.com", "short1A")]
    [InlineData("Jane", "jane@example.com", "nouppercase1")]
    [InlineData("Jane", "jane@example.com", "NOLOWERCASE1")]
    [InlineData("Jane", "jane@example.com", "NoDigitsHere")]
    public void Register_WithInvalidData_IsInvalid(string name, string email, string password) =>
        Assert.False(_register.Validate(new RegisterRequest(name, email, password)).IsValid);

    [Theory]
    [InlineData("", "x")]
    [InlineData("jane@example.com", "")]
    [InlineData("bad", "x")]
    public void Login_WithMissingOrInvalidFields_IsInvalid(string email, string password) =>
        Assert.False(_login.Validate(new LoginRequest(email, password)).IsValid);
}
