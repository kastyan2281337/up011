using System.ComponentModel.DataAnnotations;

namespace Admissions.Application.DTOs.Ocr;

public class CertificateGradeDto
{
    public string Subject { get; set; } = string.Empty;
    public int Grade { get; set; }
}

public class RecognizedFieldsDto
{
    // Passport fields
    public string? LastName { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public string? BirthDate { get; set; }
    public string? Gender { get; set; }
    public string? PassportSeriesNumber { get; set; }
    public string? PassportIssuedBy { get; set; }
    public string? PassportIssueDate { get; set; }

    // Certificate / Diploma fields
    public string? FullName { get; set; }
    public string? InstitutionName { get; set; }
    public string? IssueDate { get; set; }
    public string? DocumentNumber { get; set; }
    public string? EducationBase { get; set; }
    public List<CertificateGradeDto> Grades { get; set; } = new();
    public decimal? CalculatedAverageScore { get; set; }

    // Optional SNILS
    public string? Snils { get; set; }
}

public class RecognizedDataDto
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public string ExtractedText { get; set; } = string.Empty;
    public RecognizedFieldsDto Fields { get; set; } = new();
    public double? Confidence { get; set; }
    public string EngineUsed { get; set; } = string.Empty;
    public bool IsConfirmed { get; set; }
    public DateTime ProcessedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string? WarningMessage { get; set; }
}

public class RunOcrRequestDto
{
    /// <summary>
    /// Движок распознавания: auto, tesseract, paddleocr, easyocr.
    /// </summary>
    public string Engine { get; set; } = "auto";

    /// <summary>
    /// Явное согласие абитуриента на передачу извлечённого текста во внешний AI API (OpenAI), если он настроен администратором.
    /// </summary>
    public bool AllowExternalAiConsent { get; set; }
}

public class ConfirmRecognizedDataRequestDto
{
    [Required]
    public RecognizedFieldsDto Fields { get; set; } = new();

    /// <summary>
    /// Автоматически подставить подтверждённые поля в профиль/анкету абитуриента.
    /// </summary>
    public bool ApplyToProfile { get; set; } = true;
}

public class OcrHealthDto
{
    public bool TesseractAvailable { get; set; }
    public string? TesseractVersion { get; set; }
    public bool RussianLanguagePackAvailable { get; set; }
    public bool EnglishLanguagePackAvailable { get; set; }
    public bool PythonAvailable { get; set; }
    public bool PaddleOcrAvailable { get; set; }
    public bool EasyOcrAvailable { get; set; }
    public bool PdfTextExtractionAvailable { get; set; } = true;
    public bool ExternalOpenAiConfigured { get; set; }
    public string DiagnosticMessage { get; set; } = string.Empty;
    public string InstallInstructions { get; set; } = string.Empty;
}
