using System.Text.Json;
using Admissions.Application.DTOs.Applicants;
using Admissions.Application.DTOs.Applications;
using Admissions.Application.DTOs.Catalog;
using Admissions.Application.DTOs.Documents;
using Admissions.Application.DTOs.Ocr;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;

namespace Admissions.Application.Common;

public static class DomainMappers
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static int CalculateProfileCompleteness(Applicant a)
    {
        var d = a.DocumentsData;
        var checks = new bool[]
        {
            !string.IsNullOrWhiteSpace(a.LastName),
            !string.IsNullOrWhiteSpace(a.FirstName),
            a.BirthDate.HasValue,
            a.Gender.HasValue,
            !string.IsNullOrWhiteSpace(a.Phone),
            !string.IsNullOrWhiteSpace(a.Address),
            !string.IsNullOrWhiteSpace(d?.Snils),
            !string.IsNullOrWhiteSpace(d?.PassportSeriesNumber),
            d?.StudyBaseId.HasValue == true || d?.StudyBase != null,
            !string.IsNullOrWhiteSpace(d?.CertificateNumber) && d?.AverageCertificateScore.HasValue == true
        };

        var filled = checks.Count(c => c);
        return (int)Math.Round(filled * 100.0 / checks.Length);
    }

    public static EducationBase? ResolveEducationBase(ApplicantDocumentsData? docsData)
    {
        if (docsData == null) return null;
        if (docsData.StudyBase != null) return docsData.StudyBase.Code;
        return docsData.StudyBaseId switch
        {
            1 => EducationBase.Grade9,
            2 => EducationBase.Grade11,
            _ => null
        };
    }

    public static ApplicantProfileDto ToProfileDto(Applicant a, string email, bool isEditable)
    {
        var d = a.DocumentsData;
        return new ApplicantProfileDto
        {
            Id = a.Id,
            UserId = a.UserId,
            Email = email,
            LastName = a.LastName,
            FirstName = a.FirstName,
            MiddleName = a.MiddleName,
            BirthDate = a.BirthDate,
            Gender = a.Gender,
            Phone = a.Phone,
            Address = a.Address,
            IsStudent = a.IsStudent,
            LivesInDormitory = a.LivesInDormitory,
            Snils = d?.Snils,
            PassportSeriesNumber = d?.PassportSeriesNumber,
            PassportIssuedBy = d?.PassportIssuedBy,
            PassportIssueDate = d?.PassportIssueDate,
            EducationBase = ResolveEducationBase(d),
            PreviousSchoolName = d?.PreviousSchoolName,
            CertificateNumber = d?.CertificateNumber,
            CertificateIssueDate = d?.CertificateIssueDate,
            AverageCertificateScore = d?.AverageCertificateScore,
            CompletenessPercent = CalculateProfileCompleteness(a),
            IsEditable = isEditable,
            UpdatedAt = a.UpdatedAt
        };
    }

    public static ProgramDto ToProgramDto(StudyProgram p) => new()
    {
        Id = p.Id,
        OrganizationId = p.OrganizationId,
        OrganizationName = p.Organization.Name,
        OrganizationShortName = p.Organization.ShortName,
        SubjectId = p.SubjectId,
        Name = p.Subject.Name,
        Code = p.Subject.Code,
        EducationLevel = p.EducationLevel.Name,
        BaseEducation = p.StudyBase.Code,
        EducationForm = p.EducationForm.Code,
        EducationBasis = p.EducationBasis.Code,
        DurationMonths = p.DurationMonths,
        BudgetSeats = p.BudgetSeats,
        PaidSeats = p.PaidSeats,
        RequiresMedicalCertificate = p.RequiresMedicalCertificate,
        RequiresEntranceTest = p.RequiresEntranceTest,
        Description = p.Description,
        IsActive = p.IsActive
    };

    public static ApplicationListItemDto ToListItemDto(Domain.Entities.Application app) => new()
    {
        Id = app.Id,
        ApplicantId = app.ApplicantId,
        ApplicantFullName = FormatFullName(app.Applicant.LastName, app.Applicant.FirstName, app.Applicant.MiddleName, app.Applicant.User.Email),
        ApplicantEmail = app.Applicant.User.Email,
        IsStudent = app.Applicant.IsStudent,
        Snils = app.Applicant.DocumentsData?.Snils,
        AverageCertificateScore = app.Applicant.DocumentsData?.AverageCertificateScore,
        ProgramId = app.ProgramId,
        SubjectId = app.Program.SubjectId,
        ProgramCode = app.Program.Subject.Code,
        ProgramName = app.Program.Subject.Name,
        OrganizationShortName = app.Program.Organization.ShortName,
        BaseEducation = app.Program.StudyBase.Code,
        EducationForm = app.Program.EducationForm.Code,
        EducationBasis = app.Program.EducationBasis.Code,
        RequiresMedicalCertificate = app.Program.RequiresMedicalCertificate,
        Priority = app.Priority,
        OriginalSubmitted = app.OriginalSubmitted,
        Status = app.Status,
        EnrollmentStatus = app.Enrollment?.Status,
        GroupId = app.Enrollment?.GroupId,
        GroupName = app.Enrollment?.Group?.Name,
        Comment = app.Comment,
        DocumentsCount = app.Documents.Count,
        CreatedAt = app.CreatedAt,
        SubmittedAt = app.SubmittedAt
    };

    public static ApplicationEnrollmentDto ToEnrollmentDto(ApplicationEnrollment e) => new()
    {
        Id = e.Id,
        ApplicationId = e.ApplicationId,
        ApplicantId = e.ApplicantId,
        ApplicantFullName = FormatFullName(e.Applicant.LastName, e.Applicant.FirstName, e.Applicant.MiddleName, e.Applicant.User.Email),
        IsStudent = e.Applicant.IsStudent,
        ProgramId = e.ProgramId,
        ProgramCode = e.Program.Subject.Code,
        ProgramName = e.Program.Subject.Name,
        SubjectId = e.Program.SubjectId,
        Status = e.Status,
        GroupId = e.GroupId,
        GroupName = e.Group?.Name,
        UpdatedAt = e.UpdatedAt
    };

    public static DocumentDto ToDocumentDto(Document doc) => new()
    {
        Id = doc.Id,
        ApplicantId = doc.ApplicantId,
        ApplicationId = doc.ApplicationId,
        DocumentType = doc.DocumentType,
        FileName = doc.FileName,
        ContentType = doc.ContentType,
        FileSizeBytes = doc.FileSizeBytes,
        UploadedAt = doc.UploadedAt,
        VerificationStatus = doc.VerificationStatus,
        VerificationComment = doc.VerificationComment,
        HasRecognizedData = doc.RecognizedData != null,
        RecognizedData = doc.RecognizedData == null ? null : ToRecognizedDataDto(doc.RecognizedData)
    };

    public static RecognizedDataDto ToRecognizedDataDto(RecognizedData rd)
    {
        RecognizedFieldsDto fields;
        try
        {
            fields = JsonSerializer.Deserialize<RecognizedFieldsDto>(rd.RecognizedFields, JsonOptions) ?? new RecognizedFieldsDto();
        }
        catch
        {
            fields = new RecognizedFieldsDto();
        }

        return new RecognizedDataDto
        {
            Id = rd.Id,
            DocumentId = rd.DocumentId,
            ExtractedText = rd.ExtractedText,
            Fields = fields,
            Confidence = rd.Confidence,
            EngineUsed = rd.EngineUsed,
            IsConfirmed = rd.IsConfirmed,
            ProcessedAt = rd.ProcessedAt,
            ConfirmedAt = rd.ConfirmedAt
        };
    }

    public static string FormatFullName(string? last, string? first, string? middle, string fallback)
    {
        var parts = new[] { last, first, middle }.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
        return parts.Length > 0 ? string.Join(" ", parts) : fallback;
    }

    public static string MaskSnils(string? snils)
    {
        if (string.IsNullOrWhiteSpace(snils)) return "—";
        var trimmed = snils.Trim();
        return trimmed.Length >= 5 ? $"***-***-{trimmed[^5..]}" : "***";
    }

    public static bool CanApplicantEditApplication(ApplicationStatus status) =>
        status is ApplicationStatus.Draft or ApplicationStatus.NeedsCorrection;

    public static EnrollmentStatus MapToEnrollmentStatus(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Accepted => EnrollmentStatus.Accepted,
        ApplicationStatus.Rejected => EnrollmentStatus.Rejected,
        ApplicationStatus.Enrolled => EnrollmentStatus.Enrolled,
        _ => EnrollmentStatus.Submitted
    };
}
