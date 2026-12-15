using System.Security.Cryptography;
using Admissions.Api.Extensions;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Auth;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenGenerator _jwt;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public AuthController(
        IAdmissionsDbContext db,
        IPasswordHasher hasher,
        IJwtTokenGenerator jwt,
        IEmailSender emailSender,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        _db = db;
        _hasher = hasher;
        _jwt = jwt;
        _emailSender = emailSender;
        _configuration = configuration;
        _environment = environment;
    }

    /// <summary>
    /// Шаг 1 регистрации (2FA): создание учётной записи и отправка 6-значного кода подтверждения на email.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginChallengeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LoginChallengeDto>> Register([FromBody] RegisterRequestDto request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var existingUser = await _db.Users
            .Include(u => u.Applicant)
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        User user;
        if (existingUser != null)
        {
            if (existingUser.EmailConfirmed)
                throw new ApiException(409, "Пользователь с таким email уже зарегистрирован.", "email_exists");

            existingUser.PasswordHash = _hasher.Hash(request.Password);
            if (existingUser.Applicant != null)
            {
                existingUser.Applicant.LastName = request.LastName.Trim();
                existingUser.Applicant.FirstName = request.FirstName.Trim();
                existingUser.Applicant.MiddleName = string.IsNullOrWhiteSpace(request.MiddleName) ? null : request.MiddleName.Trim();
                existingUser.Applicant.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
                existingUser.Applicant.UpdatedAt = DateTime.UtcNow;
            }
            user = existingUser;
            await _db.SaveChangesAsync(ct);
        }
        else
        {
            user = new User
            {
                Email = email,
                PasswordHash = _hasher.Hash(request.Password),
                Role = UserRole.Applicant,
                IsActive = true,
                EmailConfirmed = false,
                CreatedAt = DateTime.UtcNow
            };

            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);

            var applicant = new Applicant
            {
                UserId = user.Id,
                LastName = request.LastName.Trim(),
                FirstName = request.FirstName.Trim(),
                MiddleName = string.IsNullOrWhiteSpace(request.MiddleName) ? null : request.MiddleName.Trim(),
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                IsStudent = false,
                LivesInDormitory = false,
                UpdatedAt = DateTime.UtcNow
            };

            _db.Applicants.Add(applicant);
            await _db.SaveChangesAsync(ct);

            _db.ApplicantDocumentsData.Add(new ApplicantDocumentsData
            {
                ApplicantId = applicant.Id,
                UpdatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(ct);

            user.Applicant = applicant;
        }

        var challenge = await CreateAndSendTwoFactorCodeAsync(user, ct);
        return StatusCode(StatusCodes.Status201Created, challenge);
    }

    /// <summary>
    /// Вход в систему по email и паролю без повторной отправки кода 2FA (сразу выдаёт JWT на 24 часа).
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequestDto request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Applicant)
            .Include(u => u.Employee)
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user == null || !_hasher.Verify(request.Password, user.PasswordHash))
            throw new ApiException(401, "Неверный email или пароль.", "invalid_credentials");

        if (!user.IsActive)
            throw new ApiException(403, "Учётная запись деактивирована администратором.", "account_disabled");

        if (!user.EmailConfirmed)
            throw new ApiException(403, "Email не подтверждён. Завершите подтверждение кодом из письма при регистрации.", "email_not_confirmed");

        var displayName = ResolveDisplayName(user);
        var (token, expiresAt) = _jwt.GenerateToken(user, displayName);

        return Ok(new AuthResponseDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = BuildUserSummary(user, displayName)
        });
    }

    /// <summary>
    /// Упрощённая выдача суточного (24 часа) JWT-токена для админки, Swagger и интеграций (без 2FA).
    /// </summary>
    [HttpPost("token")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public Task<ActionResult<AuthResponseDto>> IssueToken([FromBody] LoginRequestDto request, CancellationToken ct) =>
        Login(request, ct);

    /// <summary>
    /// Шаг 2 регистрации: проверка 6-значного кода подтверждения почты и выдача JWT-токена на 24 часа.
    /// </summary>
    [HttpPost("verify-2fa")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AuthResponseDto>> VerifyTwoFactor(
        [FromBody] VerifyTwoFactorRequestDto request,
        CancellationToken ct)
    {
        var token = request.ChallengeToken.Trim();
        var record = await _db.TwoFactorCodes
            .Include(t => t.User).ThenInclude(u => u.Applicant)
            .Include(t => t.User).ThenInclude(u => u.Employee)
            .FirstOrDefaultAsync(t => t.ChallengeToken == token, ct)
            ?? throw new ApiException(401, "Сессия подтверждения не найдена или устарела. Пройдите регистрацию заново.", "invalid_2fa_challenge");

        if (record.IsUsed)
            throw new ApiException(401, "Этот код уже был использован. Запросите новый код.", "code_already_used");

        if (record.ExpiresAt <= DateTime.UtcNow)
            throw new ApiException(401, "Срок действия кода истёк. Запросите новый код.", "code_expired");

        if (record.Attempts >= 5)
            throw new ApiException(401, "Превышено количество неверных попыток ввода кода.", "too_many_attempts");

        var submittedCode = request.Code.Trim();
        if (!string.Equals(record.Code, submittedCode, StringComparison.Ordinal))
        {
            record.Attempts += 1;
            await _db.SaveChangesAsync(ct);
            throw new ApiException(401, $"Неверный код подтверждения (осталось попыток: {Math.Max(0, 5 - record.Attempts)}).", "invalid_2fa_code");
        }

        if (!record.User.IsActive)
            throw new ApiException(403, "Учётная запись деактивирована администратором.", "account_disabled");

        record.IsUsed = true;
        record.User.EmailConfirmed = true;
        await _db.SaveChangesAsync(ct);

        var displayName = ResolveDisplayName(record.User);
        var (jwtToken, expiresAt) = _jwt.GenerateToken(record.User, displayName);

        return Ok(new AuthResponseDto
        {
            Token = jwtToken,
            ExpiresAt = expiresAt,
            User = BuildUserSummary(record.User, displayName)
        });
    }

    /// <summary>
    /// Повторная отправка 6-значного кода подтверждения при регистрации.
    /// </summary>
    [HttpPost("resend-2fa")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginChallengeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginChallengeDto>> ResendTwoFactor(
        [FromBody] ResendTwoFactorRequestDto request,
        CancellationToken ct)
    {
        var existing = await _db.TwoFactorCodes
            .Include(t => t.User).ThenInclude(u => u.Applicant)
            .Include(t => t.User).ThenInclude(u => u.Employee)
            .FirstOrDefaultAsync(t => t.ChallengeToken == request.ChallengeToken.Trim(), ct)
            ?? throw new ApiException(401, "Сессия подтверждения не найдена. Выполните регистрацию заново.", "invalid_2fa_challenge");

        existing.IsUsed = true;
        var nextChallenge = await CreateAndSendTwoFactorCodeAsync(existing.User, ct);
        return Ok(nextChallenge);
    }

    /// <summary>
    /// Выпуск администратором суточного (24 часа) токена для назначения роли пользователю при активации.
    /// </summary>
    [HttpPost("admin/role-tokens")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(RoleTokenDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RoleTokenDto>> CreateRoleToken(
        [FromBody] CreateRoleTokenRequestDto request,
        CancellationToken ct)
    {
        var adminId = User.GetUserId();
        var admin = await _db.Users.FirstOrDefaultAsync(u => u.Id == adminId, ct)
            ?? throw new ApiException(401, "Пользователь не найден.", "unauthorized");

        var rawToken = $"RT-{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}";
        var entity = new RoleToken
        {
            Token = rawToken,
            TargetRole = request.TargetRole,
            IssuedByUserId = admin.Id,
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            IsUsed = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.RoleTokens.Add(entity);
        await _db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, new RoleTokenDto
        {
            Id = entity.Id,
            Token = entity.Token,
            TargetRole = entity.TargetRole,
            IssuedByEmail = admin.Email,
            ExpiresAt = entity.ExpiresAt,
            IsUsed = entity.IsUsed,
            CreatedAt = entity.CreatedAt
        });
    }

    /// <summary>
    /// Список выпущенных суточных токенов ролей (только администратор).
    /// </summary>
    [HttpGet("admin/role-tokens")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<RoleTokenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RoleTokenDto>>> GetRoleTokens(CancellationToken ct)
    {
        var items = await _db.RoleTokens
            .Include(t => t.IssuedByUser)
            .Include(t => t.UsedByUser)
            .OrderByDescending(t => t.CreatedAt)
            .Take(50)
            .Select(t => new RoleTokenDto
            {
                Id = t.Id,
                Token = t.Token,
                TargetRole = t.TargetRole,
                IssuedByEmail = t.IssuedByUser.Email,
                ExpiresAt = t.ExpiresAt,
                IsUsed = t.IsUsed,
                UsedByEmail = t.UsedByUser != null ? t.UsedByUser.Email : null,
                UsedAt = t.UsedAt,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>
    /// Применение выданного администратором суточного токена: присваивает пользователю роль из токена и обновляет JWT на 24 часа.
    /// </summary>
    [HttpPost("apply-role-token")]
    [Authorize]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponseDto>> ApplyRoleToken(
        [FromBody] ApplyRoleTokenRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var user = await _db.Users
            .Include(u => u.Applicant)
            .Include(u => u.Employee)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new ApiException(404, "Пользователь не найден.", "user_not_found");

        var tokenStr = request.Token.Trim();
        var roleToken = await _db.RoleTokens.FirstOrDefaultAsync(t => t.Token == tokenStr, ct)
            ?? throw new ApiException(404, "Токен назначения роли не найден.", "role_token_not_found");

        if (roleToken.IsUsed)
            throw new ApiException(409, "Этот токен уже был использован.", "role_token_already_used");

        if (roleToken.ExpiresAt <= DateTime.UtcNow)
            throw new ApiException(400, "Срок действия суточного токена истёк.", "role_token_expired");

        user.Role = roleToken.TargetRole;

        if (roleToken.TargetRole != UserRole.Applicant && user.Employee == null)
        {
            var empName = user.Applicant != null
                ? DomainMappers.FormatFullName(user.Applicant.LastName, user.Applicant.FirstName, user.Applicant.MiddleName, user.Email)
                : user.Email;

            var emp = new Employee
            {
                UserId = user.Id,
                FullName = empName,
                Position = roleToken.TargetRole == UserRole.Admin ? "Администратор" : "Сотрудник приёмной комиссии",
                Department = "Приёмная комиссия"
            };
            _db.Employees.Add(emp);
            user.Employee = emp;
        }

        roleToken.IsUsed = true;
        roleToken.UsedByUserId = user.Id;
        roleToken.UsedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        var displayName = ResolveDisplayName(user);
        var (jwtToken, expiresAt) = _jwt.GenerateToken(user, displayName);

        return Ok(new AuthResponseDto
        {
            Token = jwtToken,
            ExpiresAt = expiresAt,
            User = BuildUserSummary(user, displayName)
        });
    }

    /// <summary>
    /// Упрощённый вход администратора (выдаёт 24ч JWT сразу без 2FA, проверяет роль Admin).
    /// </summary>
    [HttpPost("admin-token")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AuthResponseDto>> IssueAdminToken([FromBody] LoginRequestDto request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Applicant)
            .Include(u => u.Employee)
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user == null || !_hasher.Verify(request.Password, user.PasswordHash))
            throw new ApiException(401, "Неверный email или пароль.", "invalid_credentials");

        if (!user.IsActive)
            throw new ApiException(403, "Учётная запись деактивирована администратором.", "account_disabled");

        if (user.Role != UserRole.Admin)
            throw new ApiException(403, "Для получения админ-токена требуется роль Admin.", "admin_role_required");

        var displayName = ResolveDisplayName(user);
        var (token, expiresAt) = _jwt.GenerateToken(user, displayName);

        return Ok(new AuthResponseDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = BuildUserSummary(user, displayName)
        });
    }

    /// <summary>
    /// Получение информации о неистекающем мастер-токене из конфигурации (ApiAuth:MasterToken, только Admin).
    /// </summary>
    [HttpGet("api-tokens/master")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(MasterTokenInfoDto), StatusCodes.Status200OK)]
    public ActionResult<MasterTokenInfoDto> GetMasterApiTokenInfo()
    {
        var master = _configuration["ApiAuth:MasterToken"]?.Trim();
        return Ok(new MasterTokenInfoDto
        {
            IsConfigured = !string.IsNullOrEmpty(master),
            MasterToken = string.IsNullOrEmpty(master) ? null : master
        });
    }

    /// <summary>
    /// Выпуск неистекающего API-токена (сохраняется в БД, работает в Authorization: Bearer и X-Api-Key без срока истечения).
    /// </summary>
    [HttpPost("api-tokens")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ApiTokenDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiTokenDto>> CreateApiToken(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateApiTokenRequestDto? request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var admin = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new ApiException(401, "Пользователь не найден.", "unauthorized");

        var name = string.IsNullOrWhiteSpace(request?.Name) ? "Внешнее API" : request!.Name.Trim();
        var role = request?.Role ?? UserRole.Admin;
        var rawToken = $"API-{Convert.ToHexString(RandomNumberGenerator.GetBytes(20))}";

        var entity = new ApiToken
        {
            Name = name,
            Token = rawToken,
            Role = role,
            CreatedByUserId = admin.Id,
            IsRevoked = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.ApiTokens.Add(entity);
        await _db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, new ApiTokenDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Token = entity.Token,
            Role = entity.Role,
            CreatedByEmail = admin.Email,
            IsRevoked = entity.IsRevoked,
            LastUsedAt = entity.LastUsedAt,
            CreatedAt = entity.CreatedAt
        });
    }

    /// <summary>
    /// Список всех выпущенных неистекающих API-токенов (только администратор).
    /// </summary>
    [HttpGet("api-tokens")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<ApiTokenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ApiTokenDto>>> GetApiTokens(CancellationToken ct)
    {
        var items = await _db.ApiTokens
            .Include(t => t.CreatedByUser)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new ApiTokenDto
            {
                Id = t.Id,
                Name = t.Name,
                Token = t.Token,
                Role = t.Role,
                CreatedByEmail = t.CreatedByUser.Email,
                IsRevoked = t.IsRevoked,
                LastUsedAt = t.LastUsedAt,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>
    /// Отзыв неистекающего API-токена (после отзыва токен перестаёт приниматься).
    /// </summary>
    [HttpDelete("api-tokens/{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeApiToken(int id, CancellationToken ct)
    {
        var entity = await _db.ApiTokens.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new ApiException(404, "API-токен не найден.", "api_token_not_found");

        entity.IsRevoked = true;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Выход из системы (подтверждение завершения сессии на клиенте).
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Logout() => Ok(new { message = "Сессия завершена." });

    /// <summary>
    /// Получение профиля текущего авторизованного пользователя.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserSummaryDto>> Me(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var user = await _db.Users
            .Include(u => u.Applicant)
            .Include(u => u.Employee)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new ApiException(404, "Пользователь не найден.", "user_not_found");

        return Ok(BuildUserSummary(user, ResolveDisplayName(user)));
    }

    private async Task<LoginChallengeDto> CreateAndSendTwoFactorCodeAsync(User user, CancellationToken ct)
    {
        var oldCodes = await _db.TwoFactorCodes
            .Where(c => c.UserId == user.Id && !c.IsUsed)
            .ToListAsync(ct);
        foreach (var old in oldCodes)
            old.IsUsed = true;

        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var challengeToken = Guid.NewGuid().ToString("N");
        var expiresAt = DateTime.UtcNow.AddMinutes(5);

        _db.TwoFactorCodes.Add(new TwoFactorCode
        {
            UserId = user.Id,
            ChallengeToken = challengeToken,
            Code = code,
            ExpiresAt = expiresAt,
            IsUsed = false,
            Attempts = 0,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        var displayName = ResolveDisplayName(user);
        var sentViaSmtp = await _emailSender.SendTwoFactorCodeAsync(user.Email, displayName, code, ct);

        var exposeDevCode = !sentViaSmtp &&
            (_environment.IsDevelopment() ||
             !bool.TryParse(_configuration["Auth:ExposeDevTwoFactorCode"], out var expose) || expose);

        return new LoginChallengeDto
        {
            RequiresTwoFactor = true,
            ChallengeToken = challengeToken,
            Email = user.Email,
            ExpiresAt = expiresAt,
            DeliveryMethod = sentViaSmtp ? "Email (SMTP)" : "Dev-режим (консоль/подсказка)",
            SentViaSmtp = sentViaSmtp,
            Message = sentViaSmtp
                ? $"6-значный код подтверждения отправлен на {user.Email}."
                : $"SMTP не настроен — используйте тестовый код из Dev-уведомления (или логов сервера) для {user.Email}.",
            DevCodeHint = exposeDevCode ? code : null
        };
    }

    private static string ResolveDisplayName(User user)
    {
        if (user.Employee != null) return user.Employee.FullName;
        if (user.Applicant != null)
            return DomainMappers.FormatFullName(user.Applicant.LastName, user.Applicant.FirstName, user.Applicant.MiddleName, user.Email);
        return user.Email;
    }

    private static UserSummaryDto BuildUserSummary(User user, string displayName) => new()
    {
        Id = user.Id,
        Email = user.Email,
        Role = user.Role,
        RoleName = user.Role.ToString(),
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
        DisplayName = displayName,
        ApplicantId = user.Applicant?.Id,
        EmployeeId = user.Employee?.Id,
        IsStudent = user.Applicant?.IsStudent,
        LivesInDormitory = user.Applicant?.LivesInDormitory
    };
}
