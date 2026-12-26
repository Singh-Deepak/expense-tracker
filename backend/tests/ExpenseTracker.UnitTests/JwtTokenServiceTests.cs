using ExpenseTracker.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ExpenseTracker.UnitTests;

public class JwtTokenServiceTests
{
    private static JwtTokenService CreateService(int expiryMinutes = 30) => new(Options.Create(new JwtOptions
    {
        Issuer = "issuer",
        Audience = "audience",
        SecretKey = new string('s', 64),
        ExpiryMinutes = expiryMinutes
    }));

    [Fact]
    public void CreateToken_ContainsUserClaimsAndExpiry()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = "jane@example.com", FullName = "Jane Doe" };

        var (token, expiresAtUtc) = CreateService(30).CreateToken(user);
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);

        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal("jane@example.com", jwt.GetClaim(JwtRegisteredClaimNames.Email).Value);
        Assert.Equal("issuer", jwt.Issuer);
        Assert.InRange(expiresAtUtc, DateTime.UtcNow.AddMinutes(29), DateTime.UtcNow.AddMinutes(31));
    }
}
