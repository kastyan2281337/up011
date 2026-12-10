using System.ComponentModel.DataAnnotations;
using Admissions.Application.DTOs.Applicants;
using Admissions.Application.DTOs.Applications;
using Admissions.Application.DTOs.Ocr;
using Admissions.Domain.Enums;

namespace Admissions.Application.DTOs.Documents;

public class DocumentDto
{
    public Guid Id { get; set; }
    public Guid ApplicantId { get; set; }
    public Guid ApplicationId { get; set; }
    public DocumentType DocumentType { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime UploadedAt { get; set; }
    public DocumentVerificationStatus VerificationStatus { get; set; }
    public string? VerificationComment { get; set; }
    public bool HasRecognizedData { get; set; }
    public RecognizedDataDto? RecognizedData { get; set; }
}

public class AttachExistingDocumentRequestDto
{
    [Required]
    public Guid ApplicationId { get; set; }

    [Required]
    public Guid SourceDocumentId { get; set; }
}

public class VerifyDocumentRequestDto
{
    [Required]
    public DocumentVerificationStatus VerificationStatus { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }
}

public class ApplicationDetailDto
{
    public ApplicationListItemDto Summary { get; set; } = null!;
    public ApplicantProfileDto Applicant { get; set; } = null!;
    public IReadOnlyList<DocumentDto> Documents { get; set; } = Array.Empty<DocumentDto>();
    public IReadOnlyList<ApplicationHistoryDto> History { get; set; } = Array.Empty<ApplicationHistoryDto>();
}
