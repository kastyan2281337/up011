using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Admissions.Infrastructure.Security;

public class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Prefix = "PBKDF2";
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool IsHashed(string storedValue) =>
        !string.IsNullOrWhiteSpace(storedValue) && storedValue.StartsWith($"{Prefix}$", StringComparison.Ordinal);

    public bool Verify(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
            return false;

        if (!IsHashed(storedHash))
            return false;

        var parts = storedHash.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations))
            return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expectedHash = Convert.FromBase64String(parts[3]);
            var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedHash.Length);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }
}

public class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly IConfiguration _configuration;

    public JwtTokenGenerator(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public (string Token, DateTime ExpiresAt) GenerateToken(User user, string displayName)
    {
        var key = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var issuer = _configuration["Jwt:Issuer"] ?? "Admissions.Api";
        var audience = _configuration["Jwt:Audience"] ?? "Admissions.Client";
        var expirationMinutes = int.TryParse(_configuration["Jwt:ExpirationMinutes"], out var mins) ? mins : 1440;

        var expiresAt = DateTime.UtcNow.AddMinutes(expirationMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(ClaimTypes.Name, displayName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}

public class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public bool IsSmtpConfigured =>
        bool.TryParse(_configuration["Smtp:Enabled"], out var enabled) && enabled &&
        !string.IsNullOrWhiteSpace(_configuration["Smtp:Host"]);

    public async Task<bool> SendTwoFactorCodeAsync(
        string toEmail,
        string displayName,
        string code,
        CancellationToken cancellationToken = default)
    {
        if (!IsSmtpConfigured)
        {
            _logger.LogInformation("[2FA Dev-Fallback] Код подтверждения входа для {Email}: {Code} (действует 5 минут)", toEmail, code);
            return false;
        }

        try
        {
            var host = _configuration["Smtp:Host"]!;
            var port = int.TryParse(_configuration["Smtp:Port"], out var p) ? p : 587;
            var enableSsl = !bool.TryParse(_configuration["Smtp:EnableSsl"], out var ssl) || ssl;
            var username = _configuration["Smtp:Username"] ?? string.Empty;
            var password = _configuration["Smtp:Password"] ?? string.Empty;
            var fromEmail = string.IsNullOrWhiteSpace(_configuration["Smtp:FromEmail"])
                ? (string.IsNullOrWhiteSpace(username) ? "noreply@admissions.local" : username)
                : _configuration["Smtp:FromEmail"]!;
            var fromName = _configuration["Smtp:FromName"] ?? "Электронная приёмная абитуриентов";

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false
            };

            if (!string.IsNullOrWhiteSpace(username))
                client.Credentials = new NetworkCredential(username, password);

            using var mail = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName, Encoding.UTF8),
                Subject = "Код подтверждения входа (2FA) — Электронная приёмная",
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true,
                Body = $"""
                       <div style="font-family: Arial, sans-serif; color: #1e293b; max-width: 520px;">
                         <h2 style="color: #1d4ed8;">Подтверждение входа в систему</h2>
                         <p>Здравствуйте, <strong>{WebUtility.HtmlEncode(displayName)}</strong>!</p>
                         <p>Ваш одноразовый код для входа в ИС «Электронная приёмная абитуриентов»:</p>
                         <div style="font-size: 28px; font-weight: bold; letter-spacing: 6px; padding: 14px 20px; background: #eff6ff; border: 1px solid #bfdbfe; border-radius: 8px; display: inline-block; color: #1e3a8a;">
                           {WebUtility.HtmlEncode(code)}
                         </div>
                         <p style="margin-top: 16px; font-size: 13px; color: #64748b;">Код действителен 5 минут. Если вы не запрашивали вход, проигнорируйте это письмо.</p>
                       </div>
                       """
            };
            mail.To.Add(toEmail);

            cancellationToken.ThrowIfCancellationRequested();
            await client.SendMailAsync(mail, cancellationToken);
            _logger.LogInformation("2FA код успешно отправлен по SMTP на {Email}", toEmail);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось отправить 2FA код через SMTP для {Email}. Переход в Dev-режим.", toEmail);
            _logger.LogInformation("[2FA Fallback] Код для {Email}: {Code}", toEmail, code);
            return false;
        }
    }
}
