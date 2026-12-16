using Admissions.Domain.Enums;

namespace Admissions.Domain.Entities;

public class EducationalOrganization
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<StudyProgram> Programs { get; set; } = new List<StudyProgram>();
}

/// <summary>
/// Специальность (Subject) для 3НФ в Programs и привязки учебных групп.
/// </summary>
public class Subject
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;

    public ICollection<StudyProgram> Programs { get; set; } = new List<StudyProgram>();
    public ICollection<StudentGroup> Groups { get; set; } = new List<StudentGroup>();
}

/// <summary>
/// Учебная группа (название/код группы, специальность, год образования, курс).
/// </summary>
public class StudentGroup
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SubjectId { get; set; }
    public int AdmissionYear { get; set; } = 2026;
    public int Course { get; set; } = 1;

    public Subject Subject { get; set; } = null!;
    public ICollection<ApplicationEnrollment> Enrollments { get; set; } = new List<ApplicationEnrollment>();
}

/// <summary>
/// Справочник уровней образования (СПО и т.д.) для 3НФ в Programs.
/// </summary>
public class EducationLevelLookup
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<StudyProgram> Programs { get; set; } = new List<StudyProgram>();
}

/// <summary>
/// Справочник базы образования (9 или 11 классов) для 3НФ.
/// </summary>
public class StudyBase
{
    public int Id { get; set; }
    public EducationBase Code { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<StudyProgram> Programs { get; set; } = new List<StudyProgram>();
    public ICollection<ApplicantDocumentsData> ApplicantDocuments { get; set; } = new List<ApplicantDocumentsData>();
}

/// <summary>
/// Справочник форм обучения (очная, очно-заочная, заочная) для 3НФ.
/// </summary>
public class EducationFormLookup
{
    public int Id { get; set; }
    public EducationForm Code { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<StudyProgram> Programs { get; set; } = new List<StudyProgram>();
}

/// <summary>
/// Справочник основ обучения (бюджет, платное) для 3НФ.
/// </summary>
public class EducationBasisLookup
{
    public int Id { get; set; }
    public EducationBasis Code { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<StudyProgram> Programs { get; set; } = new List<StudyProgram>();
}

/// <summary>
/// Образовательная программа приёма в строгой 3НФ (ссылается на Subject, Organization и справочники).
/// </summary>
public class StudyProgram
{
    public int Id { get; set; }
    public int OrganizationId { get; set; }
    public int SubjectId { get; set; }
    public int EducationLevelId { get; set; }
    public int StudyBaseId { get; set; }
    public int EducationFormId { get; set; }
    public int EducationBasisId { get; set; }
    public int DurationMonths { get; set; } = 46;
    public int BudgetSeats { get; set; } = 25;
    public int PaidSeats { get; set; } = 15;
    public bool RequiresMedicalCertificate { get; set; }
    public bool RequiresEntranceTest { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public EducationalOrganization Organization { get; set; } = null!;
    public Subject Subject { get; set; } = null!;
    public EducationLevelLookup EducationLevel { get; set; } = null!;
    public StudyBase StudyBase { get; set; } = null!;
    public EducationFormLookup EducationForm { get; set; } = null!;
    public EducationBasisLookup EducationBasis { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = new List<Application>();
    public ICollection<ApplicationEnrollment> Enrollments { get; set; } = new List<ApplicationEnrollment>();
}

public class Application
{
    public int Id { get; set; }
    public int ApplicantId { get; set; }
    public int ProgramId { get; set; }
    public int Priority { get; set; } = 1;
    public bool OriginalSubmitted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAt { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;
    public string? Comment { get; set; }

    public Applicant Applicant { get; set; } = null!;
    public StudyProgram Program { get; set; } = null!;
    public ApplicationEnrollment? Enrollment { get; set; }
    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public ICollection<ApplicationHistory> History { get; set; } = new List<ApplicationHistory>();
}

/// <summary>
/// Таблица статусов заявлений и зачисления абитуриента (Абитуриент, Программа, Статус: Подано/Принято/Отказ/Поступил, Группа).
/// </summary>
public class ApplicationEnrollment
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int ApplicantId { get; set; }
    public int ProgramId { get; set; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Submitted;
    public int? GroupId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Application Application { get; set; } = null!;
    public Applicant Applicant { get; set; } = null!;
    public StudyProgram Program { get; set; } = null!;
    public StudentGroup? Group { get; set; }
}

public class Document
{
    public int Id { get; set; }
    public int ApplicantId { get; set; }
    public int ApplicationId { get; set; }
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
    public int Id { get; set; }
    public int DocumentId { get; set; }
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
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public ApplicationStatus OldStatus { get; set; }
    public ApplicationStatus NewStatus { get; set; }
    public int ChangedBy { get; set; }
    public string ChangedByName { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    public string? Comment { get; set; }

    public Application Application { get; set; } = null!;
    public User ChangedByUser { get; set; } = null!;
}

public class SystemSetting
{
    public int Id { get; set; }
    public string CampaignName { get; set; } = "Приёмная кампания СПО 2026";
    public bool IsAdmissionOpen { get; set; } = true;
    public int MaxApplicationsPerApplicant { get; set; } = 10;
    public DateOnly? ReceptionDeadline { get; set; } = new DateOnly(2026, 8, 15);
    public bool RequireOcrConfirmationBeforeSubmit { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
