using System.Security.Cryptography;
using Admissions.Api.Extensions;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Auth;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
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

            // Unconfirmed pending registration: update details and resend 2FA code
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
    /// Шаг 1 входа (2FA): проверка пароля и отправка 6-значного кода подтверждения на почту пользователя.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginChallengeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LoginChallengeDto>> Login([FromBody] LoginRequestDto request, CancellationToken ct)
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

        var challenge = await CreateAndSendTwoFactorCodeAsync(user, ct);
        return Ok(challenge);
    }

    /// <summary>
    /// Шаг 2 входа (2FA): проверка 6-значного кода из письма и выдача JWT-токена.
    /// </summary>
    [HttpPost("verify-2fa")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponseDto>> VerifyTwoFactor(
        [FromBody] VerifyTwoFactorRequestDto request,
        CancellationToken ct)
    {
        var token = request.ChallengeToken.Trim();
        var record = await _db.TwoFactorCodes
            .Include(t => t.User).ThenInclude(u => u.Applicant)
            .Include(t => t.User).ThenInclude(u => u.Employee)
            .FirstOrDefaultAsync(t => t.ChallengeToken == token, ct)
            ?? throw new ApiException(401, "Сессия 2FA не найдена или устарела. Войдите заново.", "invalid_2fa_challenge");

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
    /// Повторная отправка 6-значного кода подтверждения 2FA на email пользователя.
    /// </summary>
    [HttpPost("resend-2fa")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginChallengeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginChallengeDto>> ResendTwoFactor(
        [FromBody] ResendTwoFactorRequestDto request,
        CancellationToken ct)
    {
        var existing = await _db.TwoFactorCodes
            .Include(t => t.User).ThenInclude(u => u.Applicant)
            .Include(t => t.User).ThenInclude(u => u.Employee)
            .FirstOrDefaultAsync(t => t.ChallengeToken == request.ChallengeToken.Trim(), ct)
            ?? throw new ApiException(401, "Сессия подтверждения не найдена. Выполните вход заново.", "invalid_2fa_challenge");

        existing.IsUsed = true;
        var nextChallenge = await CreateAndSendTwoFactorCodeAsync(existing.User, ct);
        return Ok(nextChallenge);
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
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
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
        // Invalidate previous unused codes for this user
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
        IsStudent = user.Applicant?.IsStudent
    };
}
