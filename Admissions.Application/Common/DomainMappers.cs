using System.Text.Json;
using Admissions.Application.DTOs.Applicants;
using Admissions.Application.DTOs.Applications;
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
        var checks = new bool[]
        {
            !string.IsNullOrWhiteSpace(a.LastName),
            !string.IsNullOrWhiteSpace(a.FirstName),
            a.BirthDate.HasValue,
            a.Gender.HasValue,
            !string.IsNullOrWhiteSpace(a.Phone),
            !string.IsNullOrWhiteSpace(a.Address),
            !string.IsNullOrWhiteSpace(a.Snils),
            !string.IsNullOrWhiteSpace(a.PassportSeriesNumber),
            a.EducationBase.HasValue,
            !string.IsNullOrWhiteSpace(a.CertificateNumber) && a.AverageCertificateScore.HasValue
        };

        var filled = checks.Count(c => c);
        return (int)Math.Round(filled * 100.0 / checks.Length);
    }

    public static ApplicantProfileDto ToProfileDto(Applicant a, string email, bool isEditable) => new()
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
        Snils = a.Snils,
        PassportSeriesNumber = a.PassportSeriesNumber,
        PassportIssuedBy = a.PassportIssuedBy,
        PassportIssueDate = a.PassportIssueDate,
        EducationBase = a.EducationBase,
        PreviousSchoolName = a.PreviousSchoolName,
        CertificateNumber = a.CertificateNumber,
        CertificateIssueDate = a.CertificateIssueDate,
        AverageCertificateScore = a.AverageCertificateScore,
        CompletenessPercent = CalculateProfileCompleteness(a),
        IsEditable = isEditable,
        UpdatedAt = a.UpdatedAt
    };

    public static ApplicationListItemDto ToListItemDto(Domain.Entities.Application app) => new()
    {
        Id = app.Id,
        ApplicantId = app.ApplicantId,
        ApplicantFullName = FormatFullName(app.Applicant.LastName, app.Applicant.FirstName, app.Applicant.MiddleName, app.Applicant.User.Email),
        ApplicantEmail = app.Applicant.User.Email,
        Snils = app.Applicant.Snils,
        AverageCertificateScore = app.Applicant.AverageCertificateScore,
        ProgramId = app.ProgramId,
        ProgramCode = app.Program.Code,
        ProgramName = app.Program.Name,
        OrganizationShortName = app.Program.Organization.ShortName,
        BaseEducation = app.Program.BaseEducation,
        EducationForm = app.Program.EducationForm,
        EducationBasis = app.Program.EducationBasis,
        RequiresMedicalCertificate = app.Program.RequiresMedicalCertificate,
        Priority = app.Priority,
        OriginalSubmitted = app.OriginalSubmitted,
        Status = app.Status,
        Comment = app.Comment,
        DocumentsCount = app.Documents.Count,
        CreatedAt = app.CreatedAt,
        SubmittedAt = app.SubmittedAt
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
}
