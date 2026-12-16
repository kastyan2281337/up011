using System.ComponentModel.DataAnnotations;
using Admissions.Domain.Enums;

namespace Admissions.Application.DTOs.Auth;

public class RegisterRequestDto
{
    [Required(ErrorMessage = "Email обязателен")]
    [EmailAddress(ErrorMessage = "Некорректный формат email")]
    [MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль обязателен")]
    [MinLength(6, ErrorMessage = "Пароль должен содержать не менее 6 символов")]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Фамилия обязательна")]
    [MaxLength(100)]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Имя обязательно")]
    [MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? MiddleName { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }
}

public class LoginRequestDto
{
    [Required(ErrorMessage = "Email обязателен")]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль обязателен")]
    public string Password { get; set; } = string.Empty;
}

public class VerifyTwoFactorRequestDto
{
    [Required(ErrorMessage = "Токен подтверждения обязателен")]
    public string ChallengeToken { get; set; } = string.Empty;

    [Required(ErrorMessage = "Код подтверждения обязателен")]
    [StringLength(6, MinimumLength = 6, ErrorMessage = "Код должен состоять из 6 цифр")]
    public string Code { get; set; } = string.Empty;
}

public class ResendTwoFactorRequestDto
{
    [Required(ErrorMessage = "Токен подтверждения обязателен")]
    public string ChallengeToken { get; set; } = string.Empty;
}

public class LoginChallengeDto
{
    public bool RequiresTwoFactor { get; set; } = true;
    public string ChallengeToken { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string DeliveryMethod { get; set; } = "Email";
    public bool SentViaSmtp { get; set; }
    public string Message { get; set; } = string.Empty;
    /// <summary>
    /// Заполняется только в Dev-режиме при отключённом SMTP для удобной проверки входа.
    /// </summary>
    public string? DevCodeHint { get; set; }
}

public class UserSummaryDto
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public int? ApplicantId { get; set; }
    public int? EmployeeId { get; set; }
    public bool? IsStudent { get; set; }
    public bool? LivesInDormitory { get; set; }
}

public class CreateRoleTokenRequestDto
{
    /// <summary>
    /// Назначаемая роль при использовании токена (Officer или Admin).
    /// </summary>
    [Required]
    public UserRole TargetRole { get; set; } = UserRole.Officer;
}

public class ApplyRoleTokenRequestDto
{
    [Required(ErrorMessage = "Укажите токен назначения роли")]
    public string Token { get; set; } = string.Empty;
}

public class RoleTokenDto
{
    public int Id { get; set; }
    public string Token { get; set; } = string.Empty;
    public UserRole TargetRole { get; set; }
    public string IssuedByEmail { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public bool IsUsed { get; set; }
    public string? UsedByEmail { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AuthResponseDto
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public UserSummaryDto User { get; set; } = null!;
}

public class CreateApiTokenRequestDto
{
    /// <summary>
    /// Понятное название интеграции или назначения токена.
    /// </summary>
    [MaxLength(150)]
    public string Name { get; set; } = "Внешнее API";

    /// <summary>
    /// Роль, с которой работает токен (по умолчанию Admin).
    /// </summary>
    public UserRole Role { get; set; } = UserRole.Admin;
}

public class ApiTokenDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string CreatedByEmail { get; set; } = string.Empty;
    public bool IsRevoked { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class MasterTokenInfoDto
{
    public bool IsConfigured { get; set; }
    public string? MasterToken { get; set; }
    public string HeaderExamples { get; set; } = "Authorization: Bearer <token> или X-Api-Key: <token>";
}
