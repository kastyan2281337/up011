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
    public void PlainTextPasswordService_ShouldStoreAndVerifyExactly()
    {
        var hasher = new PlainTextPasswordHasher();
        var stored = hasher.Hash("StrongPass123!");

        Assert.AreEqual("StrongPass123!", stored);
        Assert.IsTrue(hasher.Verify("StrongPass123!", stored));
        Assert.IsFalse(hasher.Verify("WrongPass!", stored));
    }

    [TestMethod]
    public void JwtGenerator_ShouldProduceTokenWithIntIdRoleAndEmail()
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
            Id = 2,
            Email = "test@admissions.local",
            Role = UserRole.Officer
        };

        var (token, expiresAt) = generator.GenerateToken(user, "Петров А.С.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(token));
        Assert.IsTrue(expiresAt > DateTime.UtcNow);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.AreEqual("2", parsed.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.AreEqual("Officer", parsed.Claims.First(c => c.Type == ClaimTypes.Role).Value);
        Assert.AreEqual("test@admissions.local", parsed.Claims.First(c => c.Type == ClaimTypes.Email).Value);
    }
}
