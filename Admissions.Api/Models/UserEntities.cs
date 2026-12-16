using Admissions.Domain.Enums;

namespace Admissions.Domain.Entities;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public bool EmailConfirmed { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Applicant? Applicant { get; set; }
    public Employee? Employee { get; set; }
    public ICollection<TwoFactorCode> TwoFactorCodes { get; set; } = new List<TwoFactorCode>();
    public ICollection<RoleToken> IssuedRoleTokens { get; set; } = new List<RoleToken>();
    public ICollection<ApiToken> CreatedApiTokens { get; set; } = new List<ApiToken>();
}

/// <summary>
/// Неистекающий API-токен для внешних интеграций и подключения к API (Authorization: Bearer или X-Api-Key).
/// </summary>
public class ApiToken
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Admin;
    public int CreatedByUserId { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User CreatedByUser { get; set; } = null!;
}

/// <summary>
/// Суточный токен назначения роли, выдаваемый администратором.
/// </summary>
public class RoleToken
{
    public int Id { get; set; }
    public string Token { get; set; } = string.Empty;
    public UserRole TargetRole { get; set; }
    public int IssuedByUserId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsUsed { get; set; }
    public int? UsedByUserId { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User IssuedByUser { get; set; } = null!;
    public User? UsedByUser { get; set; }
}

public class TwoFactorCode
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string ChallengeToken { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public bool IsUsed { get; set; }
    public int Attempts { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
}

public class Applicant
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string? LastName { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public DateOnly? BirthDate { get; set; }
    public Gender? Gender { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsStudent { get; set; }
    public bool LivesInDormitory { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
    public ApplicantDocumentsData? DocumentsData { get; set; }
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public ICollection<ApplicationEnrollment> Enrollments { get; set; } = new List<ApplicationEnrollment>();
    public ICollection<DormitoryRequest> DormitoryRequests { get; set; } = new List<DormitoryRequest>();
}

/// <summary>
/// Заявка на получение места в общежитии.
/// </summary>
public class DormitoryRequest
{
    public int Id { get; set; }
    public int ApplicantId { get; set; }
    public string PreferredRoomType { get; set; } = "Стандарт (2-3 места)";
    public bool HasBenefit { get; set; }
    public string? Comment { get; set; }
    public DormitoryRequestStatus Status { get; set; } = DormitoryRequestStatus.Pending;
    public int? ReviewedByUserId { get; set; }
    public string? ReviewComment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Applicant Applicant { get; set; } = null!;
    public User? ReviewedByUser { get; set; }
}

/// <summary>
/// Вынесенные паспортные данные, СНИЛС, аттестат и база образования (9/11 классов) абитуриента (1:1 к Applicants).
/// </summary>
public class ApplicantDocumentsData
{
    public int Id { get; set; }
    public int ApplicantId { get; set; }
    public string? Snils { get; set; }
    public string? PassportSeriesNumber { get; set; }
    public string? PassportIssuedBy { get; set; }
    public DateOnly? PassportIssueDate { get; set; }
    public int? StudyBaseId { get; set; }
    public string? PreviousSchoolName { get; set; }
    public string? CertificateNumber { get; set; }
    public DateOnly? CertificateIssueDate { get; set; }
    public decimal? AverageCertificateScore { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Applicant Applicant { get; set; } = null!;
    public StudyBase? StudyBase { get; set; }
}

public class Employee
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Position { get; set; }
    public string? Department { get; set; }

    public User User { get; set; } = null!;
}
