using System.ComponentModel.DataAnnotations;
using Admissions.Domain.Enums;

namespace Admissions.Application.DTOs.Applications;

public class CreateApplicationRequestDto
{
    [Required]
    public int ProgramId { get; set; }

    [Range(1, 20)]
    public int? Priority { get; set; }

    public bool OriginalSubmitted { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }
}

public class UpdateApplicationRequestDto
{
    [Range(1, 20)]
    public int Priority { get; set; } = 1;

    public bool OriginalSubmitted { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }
}

public class ChangeApplicationStatusRequestDto
{
    [Required]
    public ApplicationStatus NewStatus { get; set; }

    public int? GroupId { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }
}

public class UpdateEnrollmentRequestDto
{
    [Required]
    public EnrollmentStatus Status { get; set; }

    public int? GroupId { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }
}

public class ApplicationEnrollmentDto
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int ApplicantId { get; set; }
    public string ApplicantFullName { get; set; } = string.Empty;
    public bool IsStudent { get; set; }
    public int ProgramId { get; set; }
    public string ProgramCode { get; set; } = string.Empty;
    public string ProgramName { get; set; } = string.Empty;
    public int SubjectId { get; set; }
    public EnrollmentStatus Status { get; set; }
    public int? GroupId { get; set; }
    public string? GroupName { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class ApplicationFilterQuery
{
    public string? Search { get; set; }
    public int? ProgramId { get; set; }
    public int? OrganizationId { get; set; }
    public ApplicationStatus? Status { get; set; }
    public EducationBase? BaseEducation { get; set; }
    public EducationBasis? EducationBasis { get; set; }
    public bool? OriginalSubmitted { get; set; }
    public string SortBy { get; set; } = "createdAt";
    public string SortDir { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class ApplicationListItemDto
{
    public int Id { get; set; }
    public int ApplicantId { get; set; }
    public string ApplicantFullName { get; set; } = string.Empty;
    public string ApplicantEmail { get; set; } = string.Empty;
    public bool IsStudent { get; set; }
    public string? Snils { get; set; }
    public decimal? AverageCertificateScore { get; set; }
    public int ProgramId { get; set; }
    public int SubjectId { get; set; }
    public string ProgramCode { get; set; } = string.Empty;
    public string ProgramName { get; set; } = string.Empty;
    public string OrganizationShortName { get; set; } = string.Empty;
    public EducationBase BaseEducation { get; set; }
    public EducationForm EducationForm { get; set; }
    public EducationBasis EducationBasis { get; set; }
    public bool RequiresMedicalCertificate { get; set; }
    public int Priority { get; set; }
    public bool OriginalSubmitted { get; set; }
    public ApplicationStatus Status { get; set; }
    public EnrollmentStatus? EnrollmentStatus { get; set; }
    public int? GroupId { get; set; }
    public string? GroupName { get; set; }
    public string? Comment { get; set; }
    public int DocumentsCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
}

public class ApplicationHistoryDto
{
    public int Id { get; set; }
    public ApplicationStatus OldStatus { get; set; }
    public ApplicationStatus NewStatus { get; set; }
    public int ChangedBy { get; set; }
    public string ChangedByName { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string? Comment { get; set; }
}

public class CompetitiveRankingItemDto
{
    public int Rank { get; set; }
    public int ApplicationId { get; set; }
    public int ApplicantId { get; set; }
    public string ApplicantDisplay { get; set; } = string.Empty;
    public string? SnilsMasked { get; set; }
    public int ProgramId { get; set; }
    public string ProgramCode { get; set; } = string.Empty;
    public string ProgramName { get; set; } = string.Empty;
    public EducationBasis EducationBasis { get; set; }
    public int Priority { get; set; }
    public decimal AverageCertificateScore { get; set; }
    public bool OriginalSubmitted { get; set; }
    public ApplicationStatus Status { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public bool IsCurrentApplicant { get; set; }
}
