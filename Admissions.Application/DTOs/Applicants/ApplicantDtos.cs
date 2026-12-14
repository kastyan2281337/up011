using System.ComponentModel.DataAnnotations;
using Admissions.Domain.Enums;

namespace Admissions.Application.DTOs.Applicants;

public class ApplicantProfileDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? LastName { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public DateOnly? BirthDate { get; set; }
    public Gender? Gender { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsStudent { get; set; }
    public bool LivesInDormitory { get; set; }
    public string? Snils { get; set; }
    public string? PassportSeriesNumber { get; set; }
    public string? PassportIssuedBy { get; set; }
    public DateOnly? PassportIssueDate { get; set; }
    public EducationBase? EducationBase { get; set; }
    public string? PreviousSchoolName { get; set; }
    public string? CertificateNumber { get; set; }
    public DateOnly? CertificateIssueDate { get; set; }
    public decimal? AverageCertificateScore { get; set; }
    public int CompletenessPercent { get; set; }
    public bool IsEditable { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpdateApplicantProfileRequestDto
{
    [Required(ErrorMessage = "Фамилия обязательна")]
    [MaxLength(100)]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Имя обязательно")]
    [MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? MiddleName { get; set; }

    public DateOnly? BirthDate { get; set; }
    public Gender? Gender { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    [MaxLength(20)]
    public string? Snils { get; set; }

    [MaxLength(30)]
    public string? PassportSeriesNumber { get; set; }

    [MaxLength(300)]
    public string? PassportIssuedBy { get; set; }

    public DateOnly? PassportIssueDate { get; set; }
    public EducationBase? EducationBase { get; set; }

    [MaxLength(300)]
    public string? PreviousSchoolName { get; set; }

    [MaxLength(60)]
    public string? CertificateNumber { get; set; }

    public DateOnly? CertificateIssueDate { get; set; }

    [Range(2.0, 5.0, ErrorMessage = "Средний балл аттестата должен быть от 2.00 до 5.00")]
    public decimal? AverageCertificateScore { get; set; }
}

public class ApplicantDashboardDto
{
    public string GreetingName { get; set; } = string.Empty;
    public bool IsStudent { get; set; }
    public bool LivesInDormitory { get; set; }
    public string? EnrolledGroupName { get; set; }
    public int ProfileCompletenessPercent { get; set; }
    public bool HasSnils { get; set; }
    public decimal? AverageCertificateScore { get; set; }
    public int TotalApplications { get; set; }
    public int SubmittedApplications { get; set; }
    public int TotalDocuments { get; set; }
    public int VerifiedDocuments { get; set; }
    public int PendingOcrConfirmations { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public bool IsAdmissionOpen { get; set; }
    public DateOnly? ReceptionDeadline { get; set; }
}
