using Admissions.Api.Extensions;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Documents;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class DocumentsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;
    private readonly IFileStorageService _storage;

    public DocumentsController(IAdmissionsDbContext db, IFileStorageService storage)
    {
        _db = db;
        _storage = storage;
    }

    /// <summary>
    /// Библиотека ранее загруженных документов текущего абитуриента (для прикрепления к другим заявлениям в один клик).
    /// </summary>
    [HttpGet("my-library")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DocumentDto>>> GetMyLibrary(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var docs = await _db.Documents
            .Include(d => d.Applicant)
            .Include(d => d.RecognizedData)
            .Where(d => d.Applicant.UserId == userId)
            .OrderByDescending(d => d.UploadedAt)
            .ToListAsync(ct);

        var distinct = docs
            .GroupBy(d => new { d.FilePath, d.DocumentType })
            .Select(g => g.First())
            .Select(DomainMappers.ToDocumentDto)
            .ToList();

        return Ok(distinct);
    }

    /// <summary>
    /// Загрузка документа (паспорт, аттестат, СНИЛС, справка 086/у и др.) в формате PDF, PNG, JPG или JPEG.
    /// </summary>
    [HttpPost("upload")]
    [Authorize(Roles = "Applicant")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentDto>> Upload(
        [FromForm] Guid applicationId,
        [FromForm] DocumentType documentType,
        IFormFile file,
        CancellationToken ct)
    {
        if (file == null || file.Length == 0)
            throw new ApiException(400, "Не выбран файл для загрузки.", "file_required");

        var userId = User.GetUserId();
        var app = await _db.Applications
            .Include(a => a.Applicant)
            .FirstOrDefaultAsync(a => a.Id == applicationId, ct)
            ?? throw new ApiException(404, "Заявление не найдено.", "application_not_found");

        if (app.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к загрузке документов в чужое заявление.", "forbidden");

        if (!DomainMappers.CanApplicantEditApplication(app.Status))
            throw new ApiException(409, "Загрузка документов невозможна после отправки заявления.", "application_locked");

        await using var stream = file.OpenReadStream();
        var stored = await _storage.SaveAsync(stream, file.FileName, file.ContentType, file.Length, ct);

        var doc = new Document
        {
            Id = Guid.NewGuid(),
            ApplicantId = app.ApplicantId,
            ApplicationId = app.Id,
            DocumentType = documentType,
            FileName = Path.GetFileName(file.FileName),
            StoredFileName = stored.StoredFileName,
            FilePath = stored.RelativePath,
            ContentType = stored.ContentType,
            FileSizeBytes = stored.FileSizeBytes,
            UploadedAt = DateTime.UtcNow,
            VerificationStatus = DocumentVerificationStatus.Pending
        };

        _db.Documents.Add(doc);
        await _db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, DomainMappers.ToDocumentDto(doc));
    }

    /// <summary>
    /// Прикрепление уже загруженного документа (например, паспорта или аттестата) из библиотеки абитуриента к другому заявлению.
    /// </summary>
    [HttpPost("attach-existing")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentDto>> AttachExisting(
        [FromBody] AttachExistingDocumentRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var targetApp = await _db.Applications
            .Include(a => a.Applicant)
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId, ct)
            ?? throw new ApiException(404, "Целевое заявление не найдено.", "application_not_found");

        if (targetApp.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к целевому заявлению.", "forbidden");

        if (!DomainMappers.CanApplicantEditApplication(targetApp.Status))
            throw new ApiException(409, "Изменение документов невозможно после отправки заявления.", "application_locked");

        var sourceDoc = await _db.Documents
            .Include(d => d.Applicant)
            .Include(d => d.RecognizedData)
            .FirstOrDefaultAsync(d => d.Id == request.SourceDocumentId, ct)
            ?? throw new ApiException(404, "Исходный документ не найден.", "document_not_found");

        if (sourceDoc.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к исходному документу.", "forbidden");

        var duplicateOnTarget = await _db.Documents.AnyAsync(
            d => d.ApplicationId == targetApp.Id && d.FilePath == sourceDoc.FilePath && d.DocumentType == sourceDoc.DocumentType, ct);
        if (duplicateOnTarget)
            throw new ApiException(409, "Этот документ уже прикреплён к выбранному заявлению.", "document_already_attached");

        var newDoc = new Document
        {
            Id = Guid.NewGuid(),
            ApplicantId = targetApp.ApplicantId,
            ApplicationId = targetApp.Id,
            DocumentType = sourceDoc.DocumentType,
            FileName = sourceDoc.FileName,
            StoredFileName = sourceDoc.StoredFileName,
            FilePath = sourceDoc.FilePath,
            ContentType = sourceDoc.ContentType,
            FileSizeBytes = sourceDoc.FileSizeBytes,
            UploadedAt = DateTime.UtcNow,
            VerificationStatus = DocumentVerificationStatus.Pending
        };

        if (sourceDoc.RecognizedData != null)
        {
            newDoc.RecognizedData = new RecognizedData
            {
                Id = Guid.NewGuid(),
                DocumentId = newDoc.Id,
                ExtractedText = sourceDoc.RecognizedData.ExtractedText,
                RecognizedFields = sourceDoc.RecognizedData.RecognizedFields,
                Confidence = sourceDoc.RecognizedData.Confidence,
                EngineUsed = sourceDoc.RecognizedData.EngineUsed,
                IsConfirmed = sourceDoc.RecognizedData.IsConfirmed,
                ProcessedAt = sourceDoc.RecognizedData.ProcessedAt,
                ConfirmedAt = sourceDoc.RecognizedData.ConfirmedAt
            };
        }

        _db.Documents.Add(newDoc);
        await _db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, DomainMappers.ToDocumentDto(newDoc));
    }

    /// <summary>
    /// Просмотр или скачивание файла документа с проверкой прав доступа.
    /// </summary>
    [HttpGet("{id:guid}/file")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFile(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var doc = await _db.Documents
            .Include(d => d.Applicant)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new ApiException(404, "Документ не найден.", "document_not_found");

        if (role == UserRole.Applicant && doc.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к чужому документу.", "forbidden");

        var stream = await _storage.OpenReadAsync(doc.FilePath, ct);
        Response.Headers.ContentDisposition = $"inline; filename=\"{Uri.EscapeDataString(doc.FileName)}\"";
        return File(stream, doc.ContentType);
    }

    /// <summary>
    /// Удаление документа абитуриентом до отправки заявления (или при статусе «Требуются исправления»).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var doc = await _db.Documents
            .Include(d => d.Applicant)
            .Include(d => d.Application)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new ApiException(404, "Документ не найден.", "document_not_found");

        if (doc.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к удалению чужого документа.", "forbidden");

        if (!DomainMappers.CanApplicantEditApplication(doc.Application.Status))
            throw new ApiException(409, "Удаление документов запрещено после отправки заявления.", "application_locked");

        var path = doc.FilePath;
        _db.Documents.Remove(doc);
        await _db.SaveChangesAsync(ct);

        await _storage.DeleteIfUnreferencedAsync(path, ct);
        return NoContent();
    }

    /// <summary>
    /// Подтверждение или отклонение документа сотрудником приёмной комиссии.
    /// </summary>
    [HttpPatch("{id:guid}/verify")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentDto>> Verify(
        Guid id,
        [FromBody] VerifyDocumentRequestDto request,
        CancellationToken ct)
    {
        var doc = await _db.Documents
            .Include(d => d.RecognizedData)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new ApiException(404, "Документ не найден.", "document_not_found");

        if (request.VerificationStatus == DocumentVerificationStatus.Rejected &&
            string.IsNullOrWhiteSpace(request.Comment))
        {
            throw new ApiException(400, "При отклонении документа укажите причину в комментарии.", "comment_required");
        }

        doc.VerificationStatus = request.VerificationStatus;
        doc.VerificationComment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        await _db.SaveChangesAsync(ct);

        return Ok(DomainMappers.ToDocumentDto(doc));
    }
}
