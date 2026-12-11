using System.Globalization;
using System.Text.Json;
using Admissions.Api.Extensions;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Ocr;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class OcrController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;
    private readonly IFileStorageService _storage;
    private readonly IOcrService _ocr;
    private readonly IDocumentFieldExtractor _extractor;
    private readonly IExternalAiStructuringService _externalAi;

    public OcrController(
        IAdmissionsDbContext db,
        IFileStorageService storage,
        IOcrService ocr,
        IDocumentFieldExtractor extractor,
        IExternalAiStructuringService externalAi)
    {
        _db = db;
        _storage = storage;
        _ocr = ocr;
        _extractor = extractor;
        _externalAi = externalAi;
    }

    /// <summary>
    /// Проверка готовности модуля распознавания (Tesseract rus+eng, извлечение текста PDF, внешний AI).
    /// </summary>
    [HttpGet("health")]
    [ProducesResponseType(typeof(OcrHealthDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OcrHealthDto>> CheckHealth(CancellationToken ct) =>
        Ok(await _ocr.CheckHealthAsync(ct));

    /// <summary>
    /// Запуск OCR-распознавания и извлечения полей для загруженного документа. AI не изменяет статус заявления.
    /// </summary>
    [HttpPost("documents/{documentId:int}/recognize")]
    [ProducesResponseType(typeof(RecognizedDataDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecognizedDataDto>> Recognize(
        int documentId,
        [FromBody] RunOcrRequestDto? request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var doc = await _db.Documents
            .Include(d => d.Applicant)
            .Include(d => d.RecognizedData)
            .FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new ApiException(404, "Документ не найден.", "document_not_found");

        if (role == UserRole.Applicant && doc.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к распознаванию чужого документа.", "forbidden");

        var absPath = _storage.ResolveAbsolutePath(doc.FilePath);
        var rawResult = await _ocr.ExtractTextAsync(absPath, doc.ContentType, request?.Engine ?? "auto", ct);

        var fields = _extractor.ExtractFields(rawResult.ExtractedText, doc.DocumentType);
        var engineUsed = rawResult.EngineUsed;

        if (request?.AllowExternalAiConsent == true &&
            _externalAi.IsConfigured &&
            !string.IsNullOrWhiteSpace(rawResult.ExtractedText))
        {
            var enriched = await _externalAi.EnrichFieldsAsync(rawResult.ExtractedText, doc.DocumentType, fields, ct);
            if (enriched != null)
            {
                fields = MergeNonEmpty(fields, enriched);
                engineUsed += "+OpenAI";
            }
        }

        var fieldsJson = JsonSerializer.Serialize(fields, DomainMappers.JsonOptions);

        if (doc.RecognizedData == null)
        {
            doc.RecognizedData = new RecognizedData
            {
                DocumentId = doc.Id,
                ExtractedText = rawResult.ExtractedText,
                RecognizedFields = fieldsJson,
                Confidence = rawResult.Confidence,
                EngineUsed = engineUsed,
                IsConfirmed = false,
                ProcessedAt = DateTime.UtcNow
            };
            _db.RecognizedData.Add(doc.RecognizedData);
        }
        else
        {
            doc.RecognizedData.ExtractedText = rawResult.ExtractedText;
            doc.RecognizedData.RecognizedFields = fieldsJson;
            doc.RecognizedData.Confidence = rawResult.Confidence;
            doc.RecognizedData.EngineUsed = engineUsed;
            doc.RecognizedData.IsConfirmed = false;
            doc.RecognizedData.ConfirmedAt = null;
            doc.RecognizedData.ProcessedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);

        var dto = DomainMappers.ToRecognizedDataDto(doc.RecognizedData);
        dto.WarningMessage = rawResult.WarningMessage;
        return Ok(dto);
    }

    /// <summary>
    /// Получение ранее распознанных данных по документу.
    /// </summary>
    [HttpGet("documents/{documentId:int}")]
    [ProducesResponseType(typeof(RecognizedDataDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecognizedDataDto>> GetByDocument(int documentId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var doc = await _db.Documents
            .Include(d => d.Applicant)
            .Include(d => d.RecognizedData)
            .FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new ApiException(404, "Документ не найден.", "document_not_found");

        if (role == UserRole.Applicant && doc.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к данным чужого документа.", "forbidden");

        if (doc.RecognizedData == null)
            throw new ApiException(404, "Распознавание для данного документа ещё не выполнялось.", "ocr_not_run");

        return Ok(DomainMappers.ToRecognizedDataDto(doc.RecognizedData));
    }

    /// <summary>
    /// Подтверждение и ручная корректировка распознанных данных с подстановкой в анкету и ApplicantDocumentsData.
    /// </summary>
    [HttpPost("documents/{documentId:int}/confirm")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(RecognizedDataDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecognizedDataDto>> Confirm(
        int documentId,
        [FromBody] ConfirmRecognizedDataRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var doc = await _db.Documents
            .Include(d => d.Applicant).ThenInclude(a => a.DocumentsData)
            .Include(d => d.Application)
            .Include(d => d.RecognizedData)
            .FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new ApiException(404, "Документ не найден.", "document_not_found");

        if (doc.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к чужому документу.", "forbidden");

        if (!DomainMappers.CanApplicantEditApplication(doc.Application.Status))
            throw new ApiException(409, "Редактирование распознанных данных заблокировано после отправки заявления.", "application_locked");

        if (request.Fields.Grades.Count > 0 && !request.Fields.CalculatedAverageScore.HasValue)
        {
            request.Fields.CalculatedAverageScore = Math.Round((decimal)request.Fields.Grades.Average(g => g.Grade), 2);
        }

        var fieldsJson = JsonSerializer.Serialize(request.Fields, DomainMappers.JsonOptions);
        if (doc.RecognizedData == null)
        {
            doc.RecognizedData = new RecognizedData
            {
                DocumentId = doc.Id,
                ExtractedText = string.Empty,
                RecognizedFields = fieldsJson,
                EngineUsed = "ManualEntry",
                IsConfirmed = true,
                ProcessedAt = DateTime.UtcNow,
                ConfirmedAt = DateTime.UtcNow
            };
            _db.RecognizedData.Add(doc.RecognizedData);
        }
        else
        {
            doc.RecognizedData.RecognizedFields = fieldsJson;
            doc.RecognizedData.IsConfirmed = true;
            doc.RecognizedData.ConfirmedAt = DateTime.UtcNow;
        }

        if (request.ApplyToProfile)
            await ApplyFieldsToApplicantAsync(doc.Applicant, request.Fields, ct);

        await _db.SaveChangesAsync(ct);
        return Ok(DomainMappers.ToRecognizedDataDto(doc.RecognizedData));
    }

    private async Task ApplyFieldsToApplicantAsync(Applicant a, RecognizedFieldsDto f, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(f.LastName)) a.LastName = f.LastName.Trim();
        if (!string.IsNullOrWhiteSpace(f.FirstName)) a.FirstName = f.FirstName.Trim();
        if (!string.IsNullOrWhiteSpace(f.MiddleName)) a.MiddleName = f.MiddleName.Trim();

        if (!string.IsNullOrWhiteSpace(f.FullName) && string.IsNullOrWhiteSpace(f.LastName))
        {
            var parts = f.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 1) a.LastName = parts[0];
            if (parts.Length >= 2) a.FirstName = parts[1];
            if (parts.Length >= 3) a.MiddleName = parts[2];
        }

        if (DateOnly.TryParse(f.BirthDate, CultureInfo.InvariantCulture, out var birthDate) ||
            DateOnly.TryParseExact(f.BirthDate, "dd.MM.yyyy", out birthDate))
            a.BirthDate = birthDate;

        if (Enum.TryParse<Gender>(f.Gender, true, out var gender))
            a.Gender = gender;

        if (a.DocumentsData == null)
        {
            a.DocumentsData = new ApplicantDocumentsData { ApplicantId = a.Id };
            _db.ApplicantDocumentsData.Add(a.DocumentsData);
        }

        var d = a.DocumentsData;
        if (!string.IsNullOrWhiteSpace(f.Snils)) d.Snils = f.Snils.Trim();
        if (!string.IsNullOrWhiteSpace(f.PassportSeriesNumber)) d.PassportSeriesNumber = f.PassportSeriesNumber.Trim();
        if (!string.IsNullOrWhiteSpace(f.PassportIssuedBy)) d.PassportIssuedBy = f.PassportIssuedBy.Trim();

        if (DateOnly.TryParse(f.PassportIssueDate, CultureInfo.InvariantCulture, out var pDate) ||
            DateOnly.TryParseExact(f.PassportIssueDate, "dd.MM.yyyy", out pDate))
            d.PassportIssueDate = pDate;

        if (Enum.TryParse<EducationBase>(f.EducationBase, true, out var eduBase))
        {
            var sb = await _db.StudyBases.FirstOrDefaultAsync(b => b.Code == eduBase, ct);
            d.StudyBaseId = sb?.Id ?? (eduBase == EducationBase.Grade11 ? 2 : 1);
            d.StudyBase = sb;
        }

        if (!string.IsNullOrWhiteSpace(f.InstitutionName)) d.PreviousSchoolName = f.InstitutionName.Trim();
        if (!string.IsNullOrWhiteSpace(f.DocumentNumber)) d.CertificateNumber = f.DocumentNumber.Trim();

        if (DateOnly.TryParse(f.IssueDate, CultureInfo.InvariantCulture, out var cDate) ||
            DateOnly.TryParseExact(f.IssueDate, "dd.MM.yyyy", out cDate))
            d.CertificateIssueDate = cDate;

        if (f.CalculatedAverageScore.HasValue)
            d.AverageCertificateScore = f.CalculatedAverageScore;

        d.UpdatedAt = DateTime.UtcNow;
        a.UpdatedAt = DateTime.UtcNow;
    }

    private static RecognizedFieldsDto MergeNonEmpty(RecognizedFieldsDto local, RecognizedFieldsDto ai) => new()
    {
        LastName = local.LastName ?? ai.LastName,
        FirstName = local.FirstName ?? ai.FirstName,
        MiddleName = local.MiddleName ?? ai.MiddleName,
        BirthDate = local.BirthDate ?? ai.BirthDate,
        Gender = local.Gender ?? ai.Gender,
        PassportSeriesNumber = local.PassportSeriesNumber ?? ai.PassportSeriesNumber,
        PassportIssuedBy = local.PassportIssuedBy ?? ai.PassportIssuedBy,
        PassportIssueDate = local.PassportIssueDate ?? ai.PassportIssueDate,
        FullName = local.FullName ?? ai.FullName,
        InstitutionName = local.InstitutionName ?? ai.InstitutionName,
        IssueDate = local.IssueDate ?? ai.IssueDate,
        DocumentNumber = local.DocumentNumber ?? ai.DocumentNumber,
        EducationBase = local.EducationBase ?? ai.EducationBase,
        Grades = local.Grades.Count > 0 ? local.Grades : ai.Grades,
        CalculatedAverageScore = local.CalculatedAverageScore ?? ai.CalculatedAverageScore,
        Snils = local.Snils ?? ai.Snils
    };
}
