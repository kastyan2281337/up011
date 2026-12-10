using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Admissions.Infrastructure.Security;
using Microsoft.Extensions.Configuration;

namespace Admissions.Tests;

[TestClass]
public class PasswordAndJwtTests
{
    [TestMethod]
    public void BcryptHasher_ShouldHashAndVerifyCorrectly()
    {
        var hasher = new BcryptPasswordHasher();
        var hash = hasher.Hash("StrongPass123!");

        Assert.AreNotEqual("StrongPass123!", hash);
        Assert.IsTrue(hasher.Verify("StrongPass123!", hash));
        Assert.IsFalse(hasher.Verify("WrongPass!", hash));
    }

    [TestMethod]
    public void JwtGenerator_ShouldProduceTokenWithExpectedRoleAndEmail()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "TestSecretKey_For_UnitTests_AtLeast32Chars!",
                ["Jwt:Issuer"] = "Admissions.Api",
                ["Jwt:Audience"] = "Admissions.Client",
                ["Jwt:ExpirationMinutes"] = "60"
            })
            .Build();

        var generator = new JwtTokenGenerator(config);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "test@admissions.local",
            Role = UserRole.Officer
        };

        var (token, expiresAt) = generator.GenerateToken(user, "Петров А.С.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(token));
        Assert.IsTrue(expiresAt > DateTime.UtcNow);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.AreEqual(user.Id.ToString(), parsed.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.AreEqual("Officer", parsed.Claims.First(c => c.Type == ClaimTypes.Role).Value);
        Assert.AreEqual("test@admissions.local", parsed.Claims.First(c => c.Type == ClaimTypes.Email).Value);
    }
}
