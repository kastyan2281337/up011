using System.ComponentModel.DataAnnotations;
using Admissions.Domain.Enums;

namespace Admissions.Application.DTOs.Students;

public class VerifyStudentDormitoryRequestDto
{
    [Required(ErrorMessage = "Логин (email) обязателен")]
    [EmailAddress(ErrorMessage = "Некорректный формат email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль обязателен")]
    public string Password { get; set; } = string.Empty;
}

public class StudentDormitoryCheckDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public bool LivesInDormitory { get; set; }
}

public class StudentGroupLookupDto
{
    public int StudentId { get; set; }
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public int AdmissionYear { get; set; }
    public int Course { get; set; }
}

public class StudentFullNameDto
{
    public int Id { get; set; }
    public string? LastName { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public string FullName { get; set; } = string.Empty;
}

public class StudentListItemDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public bool IsStudent { get; set; }
    public bool LivesInDormitory { get; set; }
    public int? GroupId { get; set; }
    public string? GroupName { get; set; }
}

public class UpdateStudentDormitoryFlagDto
{
    public bool LivesInDormitory { get; set; }
}

public class EnrollStudentToGroupRequestDto
{
    [Required]
    public int ApplicantId { get; set; }

    [MaxLength(500)]
    public string? Comment { get; set; }
}

public class AssignStudentGroupRequestDto
{
    [Required]
    public int GroupId { get; set; }

    [MaxLength(500)]
    public string? Comment { get; set; }
}

public class CreateDormitoryRequestDto
{
    [Required]
    [MaxLength(100)]
    public string PreferredRoomType { get; set; } = "Стандарт (2-3 места)";

    public bool HasBenefit { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }
}

public class ReviewDormitoryRequestDto
{
    [Required]
    public DormitoryRequestStatus Status { get; set; }

    public bool? SetLivesInDormitory { get; set; }

    [MaxLength(1000)]
    public string? ReviewComment { get; set; }
}

public class DormitoryRequestDto
{
    public int Id { get; set; }
    public int ApplicantId { get; set; }
    public string ApplicantFullName { get; set; } = string.Empty;
    public string ApplicantEmail { get; set; } = string.Empty;
    public bool IsStudent { get; set; }
    public bool LivesInDormitory { get; set; }
    public string? GroupName { get; set; }
    public string PreferredRoomType { get; set; } = string.Empty;
    public bool HasBenefit { get; set; }
    public string? Comment { get; set; }
    public DormitoryRequestStatus Status { get; set; }
    public string? ReviewComment { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
