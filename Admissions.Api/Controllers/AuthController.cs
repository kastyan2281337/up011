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

    public AuthController(IAdmissionsDbContext db, IPasswordHasher hasher, IJwtTokenGenerator jwt)
    {
        _db = db;
        _hasher = hasher;
        _jwt = jwt;
    }

    /// <summary>
    /// Регистрация нового абитуриента в системе.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterRequestDto request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ApiException(409, "Пользователь с таким email уже зарегистрирован.", "email_exists");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = _hasher.Hash(request.Password),
            Role = UserRole.Applicant,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var applicant = new Applicant
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            LastName = request.LastName.Trim(),
            FirstName = request.FirstName.Trim(),
            MiddleName = string.IsNullOrWhiteSpace(request.MiddleName) ? null : request.MiddleName.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            UpdatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        _db.Applicants.Add(applicant);
        await _db.SaveChangesAsync(ct);

        var displayName = DomainMappers.FormatFullName(applicant.LastName, applicant.FirstName, applicant.MiddleName, user.Email);
        var (token, expiresAt) = _jwt.GenerateToken(user, displayName);

        return StatusCode(StatusCodes.Status201Created, new AuthResponseDto
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = new UserSummaryDto
            {
                Id = user.Id,
                Email = user.Email,
                Role = user.Role,
                RoleName = user.Role.ToString(),
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                DisplayName = displayName,
                ApplicantId = applicant.Id
            }
        });
    }

    /// <summary>
    /// Вход в систему по email и паролю (выдаёт JWT-токен).
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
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
        EmployeeId = user.Employee?.Id
    };
}
