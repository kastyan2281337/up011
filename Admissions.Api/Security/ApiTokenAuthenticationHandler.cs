using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Admissions.Application.Common;
using Admissions.Application.Interfaces;
using Admissions.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Admissions.Api.Security;

/// <summary>
/// Обработчик аутентификации по неистекающему API-токену:
/// поддерживает мастер-токен из конфигурации (ApiAuth:MasterToken) и постоянные токены из таблицы ApiTokens.
/// Принимает токен как в заголовке Authorization: Bearer &lt;token&gt;, так и в X-Api-Key: &lt;token&gt;.
/// </summary>
public class ApiTokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ApiToken";
    public const string ApiKeyHeaderName = "X-Api-Key";

    private readonly IConfiguration _configuration;
    private readonly IAdmissionsDbContext _db;

    public ApiTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IConfiguration configuration,
        IAdmissionsDbContext db)
        : base(options, logger, encoder)
    {
        _configuration = configuration;
        _db = db;
    }

    public static string? ExtractRawToken(HttpRequest request)
    {
        if (request.Headers.TryGetValue(ApiKeyHeaderName, out var apiKeyHeader))
        {
            var rawKey = apiKeyHeader.ToString().Trim();
            if (!string.IsNullOrEmpty(rawKey))
                return rawKey;
        }

        if (request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            var rawAuth = authHeader.ToString().Trim();
            if (rawAuth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                var bearer = rawAuth["Bearer ".Length..].Trim();
                if (!string.IsNullOrEmpty(bearer))
                    return bearer;
            }
        }

        return null;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = ExtractRawToken(Request);
        if (string.IsNullOrWhiteSpace(token))
            return AuthenticateResult.NoResult();

        var masterToken = _configuration["ApiAuth:MasterToken"]?.Trim();
        if (!string.IsNullOrEmpty(masterToken) && FixedTimeEquals(token, masterToken))
        {
            var admin = await _db.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRole.Admin && u.IsActive)
                .OrderBy(u => u.Id)
                .Select(u => new { u.Id, u.Email })
                .FirstOrDefaultAsync(Context.RequestAborted);

            var userId = admin?.Id ?? 1;
            var email = admin?.Email ?? "master-api@admissions.local";

            return AuthenticateResult.Success(BuildTicket(
                userId,
                email,
                UserRole.Admin,
                "Master API Token",
                "master_token"));
        }

        var apiToken = await _db.ApiTokens
            .Include(t => t.CreatedByUser)
            .FirstOrDefaultAsync(t => t.Token == token && !t.IsRevoked, Context.RequestAborted);

        if (apiToken == null)
            return AuthenticateResult.Fail("Недействительный или отозванный API-токен.");

        if (!apiToken.CreatedByUser.IsActive)
            return AuthenticateResult.Fail("Учётная запись владельца API-токена отключена.");

        apiToken.LastUsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(Context.RequestAborted);

        return AuthenticateResult.Success(BuildTicket(
            apiToken.CreatedByUserId,
            apiToken.CreatedByUser.Email,
            apiToken.Role,
            $"API: {apiToken.Name}",
            "api_token"));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.ContentType = "application/json; charset=utf-8";
        await Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new ApiErrorResponse
        {
            StatusCode = StatusCodes.Status401Unauthorized,
            ErrorCode = "unauthorized",
            Message = "Требуется авторизация (передайте корректный Bearer JWT или неистекающий API-токен)."
        }, DomainMappers.JsonOptions));
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        Response.ContentType = "application/json; charset=utf-8";
        await Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new ApiErrorResponse
        {
            StatusCode = StatusCodes.Status403Forbidden,
            ErrorCode = "forbidden",
            Message = "Недостаточно прав доступа для выполнения операции."
        }, DomainMappers.JsonOptions));
    }

    private AuthenticationTicket BuildTicket(
        int userId,
        string email,
        UserRole role,
        string displayName,
        string authType)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, role.ToString()),
            new(ClaimTypes.Name, displayName),
            new("auth_type", authType)
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        return new AuthenticationTicket(principal, Scheme.Name);
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var bytesA = Encoding.UTF8.GetBytes(a);
        var bytesB = Encoding.UTF8.GetBytes(b);
        return bytesA.Length == bytesB.Length && CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }
}
