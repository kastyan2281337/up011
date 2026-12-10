using Admissions.Domain.Enums;

namespace Admissions.Domain.Entities;

public class EducationalOrganization
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<StudyProgram> Programs { get; set; } = new List<StudyProgram>();
}

public class StudyProgram
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string EducationLevel { get; set; } = "СПО";
    public EducationBase BaseEducation { get; set; } = EducationBase.Grade9;
    public EducationForm EducationForm { get; set; } = EducationForm.FullTime;
    public EducationBasis EducationBasis { get; set; } = EducationBasis.Budget;
    public int DurationMonths { get; set; } = 46;
    public int BudgetSeats { get; set; } = 25;
    public int PaidSeats { get; set; } = 15;
    public bool RequiresMedicalCertificate { get; set; }
    public bool RequiresEntranceTest { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public EducationalOrganization Organization { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = new List<Application>();
}

public class Application
{
    public Guid Id { get; set; }
    public Guid ApplicantId { get; set; }
    public Guid ProgramId { get; set; }
    public int Priority { get; set; } = 1;
    public bool OriginalSubmitted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAt { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;
    public string? Comment { get; set; }

    public Applicant Applicant { get; set; } = null!;
    public StudyProgram Program { get; set; } = null!;
    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public ICollection<ApplicationHistory> History { get; set; } = new List<ApplicationHistory>();
}

public class Document
{
    public Guid Id { get; set; }
    public Guid ApplicantId { get; set; }
    public Guid ApplicationId { get; set; }
    public DocumentType DocumentType { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public DocumentVerificationStatus VerificationStatus { get; set; } = DocumentVerificationStatus.Pending;
    public string? VerificationComment { get; set; }

    public Applicant Applicant { get; set; } = null!;
    public Application Application { get; set; } = null!;
    public RecognizedData? RecognizedData { get; set; }
}

public class RecognizedData
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public string ExtractedText { get; set; } = string.Empty;
    public string RecognizedFields { get; set; } = "{}";
    public double? Confidence { get; set; }
    public string EngineUsed { get; set; } = string.Empty;
    public bool IsConfirmed { get; set; }
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ConfirmedAt { get; set; }

    public Document Document { get; set; } = null!;
}

public class ApplicationHistory
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public ApplicationStatus OldStatus { get; set; }
    public ApplicationStatus NewStatus { get; set; }
    public Guid ChangedBy { get; set; }
    public string ChangedByName { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    public string? Comment { get; set; }

    public Application Application { get; set; } = null!;
    public User ChangedByUser { get; set; } = null!;
}

public class SystemSetting
{
    public Guid Id { get; set; }
    public string CampaignName { get; set; } = "Приёмная кампания СПО 2026";
    public bool IsAdmissionOpen { get; set; } = true;
    public int MaxApplicationsPerApplicant { get; set; } = 10;
    public DateOnly? ReceptionDeadline { get; set; } = new DateOnly(2026, 8, 15);
    public bool RequireOcrConfirmationBeforeSubmit { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
