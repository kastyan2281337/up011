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
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
    public ApplicantDocumentsData? DocumentsData { get; set; }
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public ICollection<ApplicationEnrollment> Enrollments { get; set; } = new List<ApplicationEnrollment>();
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
