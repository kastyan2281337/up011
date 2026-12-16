using System.ComponentModel.DataAnnotations;
using Admissions.Domain.Enums;

namespace Admissions.Application.DTOs.Catalog;

public class OrganizationDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public int ProgramsCount { get; set; }
}

public class UpsertOrganizationRequestDto
{
    [Required]
    [MaxLength(300)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string ShortName { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string City { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;
}

public class SubjectDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int ProgramsCount { get; set; }
    public int GroupsCount { get; set; }
}

public class UpsertSubjectRequestDto
{
    [Required]
    [MaxLength(250)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;
}

public class GroupDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public int AdmissionYear { get; set; }
    public int Course { get; set; }
    public int StudentsCount { get; set; }
}

public class UpsertGroupRequestDto
{
    [Required]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public int SubjectId { get; set; }

    [Range(2000, 2100)]
    public int AdmissionYear { get; set; } = 2026;

    [Range(1, 6)]
    public int Course { get; set; } = 1;
}

public class ProgramDto
{
    public int Id { get; set; }
    public int OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public string OrganizationShortName { get; set; } = string.Empty;
    public int SubjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string EducationLevel { get; set; } = "СПО";
    public EducationBase BaseEducation { get; set; }
    public EducationForm EducationForm { get; set; }
    public EducationBasis EducationBasis { get; set; }
    public int DurationMonths { get; set; }
    public int BudgetSeats { get; set; }
    public int PaidSeats { get; set; }
    public bool RequiresMedicalCertificate { get; set; }
    public bool RequiresEntranceTest { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

public class UpsertProgramRequestDto
{
    [Required]
    public int OrganizationId { get; set; }

    /// <summary>
    /// Необязательный ID существующей специальности из справочника Subjects (если не указан — ищется/создаётся по Code и Name).
    /// </summary>
    public int? SubjectId { get; set; }

    [MaxLength(250)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(50)]
    public string EducationLevel { get; set; } = "СПО";

    public EducationBase BaseEducation { get; set; } = EducationBase.Grade9;
    public EducationForm EducationForm { get; set; } = EducationForm.FullTime;
    public EducationBasis EducationBasis { get; set; } = EducationBasis.Budget;

    [Range(6, 72)]
    public int DurationMonths { get; set; } = 46;

    [Range(0, 1000)]
    public int BudgetSeats { get; set; } = 25;

    [Range(0, 1000)]
    public int PaidSeats { get; set; } = 15;

    public bool RequiresMedicalCertificate { get; set; }
    public bool RequiresEntranceTest { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}
