using System.ComponentModel.DataAnnotations;
using Admissions.Domain.Enums;

namespace Admissions.Application.DTOs.Admin;

public class AdminStatsDto
{
    public int TotalApplicants { get; set; }
    public int TotalStudents { get; set; }
    public int TotalDormitoryStudents { get; set; }
    public int PendingDormitoryRequests { get; set; }
    public int TotalApplications { get; set; }
    public int DraftApplications { get; set; }
    public int SubmittedApplications { get; set; }
    public int UnderReviewApplications { get; set; }
    public int NeedsCorrectionApplications { get; set; }
    public int AcceptedApplications { get; set; }
    public int RejectedApplications { get; set; }
    public int EnrolledApplications { get; set; }
    public int TotalOrganizations { get; set; }
    public int TotalPrograms { get; set; }
    public int TotalSubjects { get; set; }
    public int TotalGroups { get; set; }
    public int TotalDocuments { get; set; }
    public IReadOnlyList<ProgramApplicationCountDto> ByProgram { get; set; } = Array.Empty<ProgramApplicationCountDto>();
}

public class ProgramApplicationCountDto
{
    public int ProgramId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int AcceptedCount { get; set; }
    public int EnrolledCount { get; set; }
    public int BudgetSeats { get; set; }
}

public class UserManagementDto
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Position { get; set; }
    public string? Department { get; set; }
    public bool? IsStudent { get; set; }
    public int ApplicationsCount { get; set; }
}

public class UserWithPasswordHashDto
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public bool EmailConfirmed { get; set; }
    public DateTime CreatedAt { get; set; }
    public string FullName { get; set; } = string.Empty;
    public bool? IsStudent { get; set; }
    public bool? LivesInDormitory { get; set; }
}

public class CreateEmployeeRequestDto
{
    [Required]
    [EmailAddress]
    [MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(6)]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Position { get; set; }

    [MaxLength(150)]
    public string? Department { get; set; }

    [Required]
    public UserRole Role { get; set; } = UserRole.Officer;
}

public class UpdateUserRoleStatusDto
{
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    [MaxLength(200)]
    public string? FullName { get; set; }
    [MaxLength(150)]
    public string? Position { get; set; }
    [MaxLength(150)]
    public string? Department { get; set; }
}

public class SystemSettingsDto
{
    public int Id { get; set; }
    [Required]
    [MaxLength(200)]
    public string CampaignName { get; set; } = string.Empty;
    public bool IsAdmissionOpen { get; set; }
    [Range(1, 50)]
    public int MaxApplicationsPerApplicant { get; set; }
    public DateOnly? ReceptionDeadline { get; set; }
    public bool RequireOcrConfirmationBeforeSubmit { get; set; }
    public DateTime UpdatedAt { get; set; }
}
