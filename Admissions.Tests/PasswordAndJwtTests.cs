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
    public void Pbkdf2PasswordHasher_ShouldHashSaltAndVerify()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash1 = hasher.Hash("StrongPass123!");
        var hash2 = hasher.Hash("StrongPass123!");

        Assert.AreNotEqual("StrongPass123!", hash1);
        Assert.AreNotEqual(hash1, hash2);
        Assert.IsTrue(hasher.IsHashed(hash1));
        Assert.IsTrue(hasher.Verify("StrongPass123!", hash1));
        Assert.IsFalse(hasher.Verify("WrongPass!", hash1));
        Assert.IsFalse(hasher.Verify("StrongPass123!", "StrongPass123!"));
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
