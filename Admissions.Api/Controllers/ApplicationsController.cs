using Admissions.Api.Extensions;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Applications;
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
public class ApplicationsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public ApplicationsController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение списка всех заявлений текущего абитуриента (отсортировано по приоритету).
    /// </summary>
    [HttpGet("my")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(IReadOnlyList<ApplicationListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ApplicationListItemDto>>> GetMyApplications(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var apps = await _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Program).ThenInclude(p => p.Organization)
            .Include(a => a.Documents)
            .Where(a => a.Applicant.UserId == userId)
            .OrderBy(a => a.Priority)
            .ThenBy(a => a.CreatedAt)
            .ToListAsync(ct);

        return Ok(apps.Select(DomainMappers.ToListItemDto).ToList());
    }

    /// <summary>
    /// Создание нового заявления (черновика) на выбранную специальность СПО.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(ApplicationListItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApplicationListItemDto>> Create(
        [FromBody] CreateApplicationRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var applicant = await _db.Applicants
            .Include(a => a.User)
            .Include(a => a.Applications)
            .FirstOrDefaultAsync(a => a.UserId == userId, ct)
            ?? throw new ApiException(404, "Профиль абитуриента не найден.", "applicant_not_found");

        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);
        if (settings is { IsAdmissionOpen: false })
            throw new ApiException(409, "Приёмная кампания в данный момент закрыта.", "admission_closed");

        var maxApps = settings?.MaxApplicationsPerApplicant ?? 10;
        if (applicant.Applications.Count >= maxApps)
            throw new ApiException(409, $"Достигнут лимит заявлений на одного абитуриента ({maxApps}).", "max_applications_reached");

        if (applicant.Applications.Any(a => a.ProgramId == request.ProgramId))
            throw new ApiException(409, "Вы уже создали заявление на эту специальность.", "duplicate_program_application");

        var program = await _db.Programs
            .Include(p => p.Organization)
            .FirstOrDefaultAsync(p => p.Id == request.ProgramId && p.IsActive && p.Organization.IsActive, ct)
            ?? throw new ApiException(404, "Выбранная специальность не найдена или неактивна.", "program_not_found");

        var priority = request.Priority ?? (applicant.Applications.Count == 0
            ? 1
            : applicant.Applications.Max(a => a.Priority) + 1);

        var entity = new Domain.Entities.Application
        {
            Id = Guid.NewGuid(),
            ApplicantId = applicant.Id,
            ProgramId = program.Id,
            Priority = priority,
            OriginalSubmitted = request.OriginalSubmitted,
            Status = ApplicationStatus.Draft,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Applications.Add(entity);
        await _db.SaveChangesAsync(ct);

        entity.Applicant = applicant;
        entity.Program = program;

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, DomainMappers.ToListItemDto(entity));
    }

    /// <summary>
    /// Обновление приоритета, отметки об оригинале аттестата или комментария в черновике/исправляемом заявлении.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(ApplicationListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApplicationListItemDto>> Update(
        Guid id,
        [FromBody] UpdateApplicationRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var app = await _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Program).ThenInclude(p => p.Organization)
            .Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Заявление не найдено.", "application_not_found");

        if (app.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к этому заявлению.", "forbidden");

        if (!DomainMappers.CanApplicantEditApplication(app.Status))
            throw new ApiException(409, "Редактирование возможно только для черновика или заявления в статусе «Требуются исправления».", "application_locked");

        app.Priority = request.Priority;
        app.OriginalSubmitted = request.OriginalSubmitted;
        app.Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        app.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Ok(DomainMappers.ToListItemDto(app));
    }

    /// <summary>
    /// Отправка заявления в приёмную комиссию (проверяет анкету, обязательные документы СПО и подтверждение OCR).
    /// </summary>
    [HttpPost("{id:guid}/submit")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(ApplicationListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApplicationListItemDto>> Submit(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var app = await _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Program).ThenInclude(p => p.Organization)
            .Include(a => a.Documents).ThenInclude(d => d.RecognizedData)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Заявление не найдено.", "application_not_found");

        if (app.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к этому заявлению.", "forbidden");

        if (!DomainMappers.CanApplicantEditApplication(app.Status))
            throw new ApiException(409, "Заявление уже отправлено.", "already_submitted");

        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);
        if (settings is { IsAdmissionOpen: false })
            throw new ApiException(409, "Приёмная кампания закрыта.", "admission_closed");

        ValidateApplicantReadyForSubmission(app, settings?.RequireOcrConfirmationBeforeSubmit ?? true);

        var oldStatus = app.Status;
        app.Status = ApplicationStatus.Submitted;
        app.SubmittedAt ??= DateTime.UtcNow;
        app.UpdatedAt = DateTime.UtcNow;

        _db.ApplicationHistory.Add(new ApplicationHistory
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            OldStatus = oldStatus,
            NewStatus = ApplicationStatus.Submitted,
            ChangedBy = userId,
            ChangedByName = DomainMappers.FormatFullName(app.Applicant.LastName, app.Applicant.FirstName, app.Applicant.MiddleName, app.Applicant.User.Email),
            ChangedAt = DateTime.UtcNow,
            Comment = oldStatus == ApplicationStatus.NeedsCorrection
                ? "Заявление повторно отправлено после внесения исправлений."
                : "Заявление отправлено абитуриентом в приёмную комиссию."
        });

        await _db.SaveChangesAsync(ct);
        return Ok(DomainMappers.ToListItemDto(app));
    }

    /// <summary>
    /// Удаление черновика заявления абитуриентом.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var app = await _db.Applications
            .Include(a => a.Applicant)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Заявление не найдено.", "application_not_found");

        if (app.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к этому заявлению.", "forbidden");

        if (app.Status != ApplicationStatus.Draft)
            throw new ApiException(409, "Удалить можно только заявление в статусе «Черновик».", "cannot_delete_submitted");

        _db.Applications.Remove(app);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Поиск, фильтрация, сортировка и пагинация всех заявлений (для сотрудника приёмной комиссии и администратора).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(PagedResult<ApplicationListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ApplicationListItemDto>>> GetAll(
        [FromQuery] ApplicationFilterQuery query,
        CancellationToken ct)
    {
        var q = _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Program).ThenInclude(p => p.Organization)
            .Include(a => a.Documents)
            .AsQueryable();

        if (query.ProgramId.HasValue)
            q = q.Where(a => a.ProgramId == query.ProgramId.Value);

        if (query.OrganizationId.HasValue)
            q = q.Where(a => a.Program.OrganizationId == query.OrganizationId.Value);

        if (query.Status.HasValue)
            q = q.Where(a => a.Status == query.Status.Value);

        if (query.BaseEducation.HasValue)
            q = q.Where(a => a.Program.BaseEducation == query.BaseEducation.Value);

        if (query.EducationBasis.HasValue)
            q = q.Where(a => a.Program.EducationBasis == query.EducationBasis.Value);

        if (query.OriginalSubmitted.HasValue)
            q = q.Where(a => a.OriginalSubmitted == query.OriginalSubmitted.Value);

        var desc = query.SortDir.Equals("desc", StringComparison.OrdinalIgnoreCase);
        q = query.SortBy.ToLowerInvariant() switch
        {
            "applicantname" => desc
                ? q.OrderByDescending(a => a.Applicant.LastName).ThenByDescending(a => a.Applicant.FirstName)
                : q.OrderBy(a => a.Applicant.LastName).ThenBy(a => a.Applicant.FirstName),
            "score" => desc
                ? q.OrderByDescending(a => a.Applicant.AverageCertificateScore ?? 0)
                : q.OrderBy(a => a.Applicant.AverageCertificateScore ?? 0),
            "status" => desc ? q.OrderByDescending(a => a.Status) : q.OrderBy(a => a.Status),
            "priority" => desc ? q.OrderByDescending(a => a.Priority) : q.OrderBy(a => a.Priority),
            "submittedat" => desc ? q.OrderByDescending(a => a.SubmittedAt ?? a.CreatedAt) : q.OrderBy(a => a.SubmittedAt ?? a.CreatedAt),
            _ => desc ? q.OrderByDescending(a => a.CreatedAt) : q.OrderBy(a => a.CreatedAt)
        };

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        int total;
        List<Domain.Entities.Application> items;

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Perform Unicode-safe case-insensitive Cyrillic matching independently of PostgreSQL LC_CTYPE locale
            var term = query.Search.Trim();
            var allFiltered = await q.ToListAsync(ct);
            var matched = allFiltered.Where(a =>
                (!string.IsNullOrEmpty(a.Applicant.LastName) && a.Applicant.LastName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(a.Applicant.FirstName) && a.Applicant.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(a.Applicant.MiddleName) && a.Applicant.MiddleName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                a.Applicant.User.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(a.Applicant.Snils) && a.Applicant.Snils.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                a.Program.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Program.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();

            total = matched.Count;
            items = matched.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }
        else
        {
            total = await q.CountAsync(ct);
            items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        }

        return Ok(new PagedResult<ApplicationListItemDto>
        {
            Items = items.Select(DomainMappers.ToListItemDto).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        });
    }

    /// <summary>
    /// Детальный просмотр заявления, анкеты абитуриента, прикреплённых документов, OCR-данных и истории статусов.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApplicationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApplicationDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var app = await _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Program).ThenInclude(p => p.Organization)
            .Include(a => a.Documents).ThenInclude(d => d.RecognizedData)
            .Include(a => a.History)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Заявление не найдено.", "application_not_found");

        if (role == UserRole.Applicant && app.Applicant.UserId != userId)
            throw new ApiException(403, "Нет доступа к просмотру чужого заявления.", "forbidden");

        return Ok(new ApplicationDetailDto
        {
            Summary = DomainMappers.ToListItemDto(app),
            Applicant = DomainMappers.ToProfileDto(
                app.Applicant,
                app.Applicant.User.Email,
                DomainMappers.CanApplicantEditApplication(app.Status)),
            Documents = app.Documents
                .OrderBy(d => d.UploadedAt)
                .Select(DomainMappers.ToDocumentDto)
                .ToList(),
            History = app.History
                .OrderByDescending(h => h.ChangedAt)
                .Select(h => new ApplicationHistoryDto
                {
                    Id = h.Id,
                    OldStatus = h.OldStatus,
                    NewStatus = h.NewStatus,
                    ChangedBy = h.ChangedBy,
                    ChangedByName = h.ChangedByName,
                    ChangedAt = h.ChangedAt,
                    Comment = h.Comment
                })
                .ToList()
        });
    }

    /// <summary>
    /// Изменение статуса заявления и добавление комментария (только сотрудник приёмной комиссии или администратор).
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(ApplicationListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApplicationListItemDto>> ChangeStatus(
        Guid id,
        [FromBody] ChangeApplicationStatusRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var actor = await _db.Users.Include(u => u.Employee).FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new ApiException(401, "Пользователь не найден.", "unauthorized");

        var app = await _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Program).ThenInclude(p => p.Organization)
            .Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Заявление не найдено.", "application_not_found");

        if (request.NewStatus is ApplicationStatus.NeedsCorrection or ApplicationStatus.Rejected &&
            string.IsNullOrWhiteSpace(request.Comment))
        {
            throw new ApiException(400, "При возврате на исправление или отклонении обязательно укажите комментарий с причиной.", "comment_required");
        }

        var oldStatus = app.Status;
        app.Status = request.NewStatus;
        if (!string.IsNullOrWhiteSpace(request.Comment))
            app.Comment = request.Comment.Trim();
        app.UpdatedAt = DateTime.UtcNow;

        var actorName = actor.Employee?.FullName ?? actor.Email;
        _db.ApplicationHistory.Add(new ApplicationHistory
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            OldStatus = oldStatus,
            NewStatus = request.NewStatus,
            ChangedBy = actor.Id,
            ChangedByName = actorName,
            ChangedAt = DateTime.UtcNow,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim()
        });

        await _db.SaveChangesAsync(ct);
        return Ok(DomainMappers.ToListItemDto(app));
    }

    /// <summary>
    /// Конкурсный рейтинг абитуриентов СПО (сортировка: оригинал аттестата → средний балл аттестата → приоритет → дата подачи).
    /// </summary>
    [HttpGet("ranking")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<CompetitiveRankingItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CompetitiveRankingItemDto>>> GetRanking(
        [FromQuery] Guid? programId,
        [FromQuery] EducationBasis? educationBasis,
        [FromQuery] bool originalOnly = false,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var q = _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Program)
            .Where(a => a.Status != ApplicationStatus.Draft && a.Status != ApplicationStatus.Rejected);

        if (programId.HasValue)
            q = q.Where(a => a.ProgramId == programId.Value);

        if (educationBasis.HasValue)
            q = q.Where(a => a.Program.EducationBasis == educationBasis.Value);

        if (originalOnly)
            q = q.Where(a => a.OriginalSubmitted);

        var apps = await q
            .OrderByDescending(a => a.OriginalSubmitted)
            .ThenByDescending(a => a.Applicant.AverageCertificateScore ?? 0m)
            .ThenBy(a => a.Priority)
            .ThenBy(a => a.SubmittedAt ?? a.CreatedAt)
            .ToListAsync(ct);

        var result = new List<CompetitiveRankingItemDto>(apps.Count);
        for (var i = 0; i < apps.Count; i++)
        {
            var a = apps[i];
            var isSelf = a.Applicant.UserId == userId;
            var fullName = DomainMappers.FormatFullName(a.Applicant.LastName, a.Applicant.FirstName, a.Applicant.MiddleName, a.Applicant.User.Email);

            var displayName = role != UserRole.Applicant || isSelf
                ? fullName
                : AnonymizeName(a.Applicant.LastName, a.Applicant.FirstName, a.Applicant.MiddleName);

            result.Add(new CompetitiveRankingItemDto
            {
                Rank = i + 1,
                ApplicationId = a.Id,
                ApplicantId = a.ApplicantId,
                ApplicantDisplay = displayName,
                SnilsMasked = role != UserRole.Applicant ? a.Applicant.Snils : DomainMappers.MaskSnils(a.Applicant.Snils),
                ProgramId = a.ProgramId,
                ProgramCode = a.Program.Code,
                ProgramName = a.Program.Name,
                EducationBasis = a.Program.EducationBasis,
                Priority = a.Priority,
                AverageCertificateScore = a.Applicant.AverageCertificateScore ?? 0m,
                OriginalSubmitted = a.OriginalSubmitted,
                Status = a.Status,
                SubmittedAt = a.SubmittedAt,
                IsCurrentApplicant = isSelf
            });
        }

        return Ok(result);
    }

    private static string AnonymizeName(string? last, string? first, string? middle)
    {
        var l = string.IsNullOrWhiteSpace(last) ? "Абитуриент" : last;
        var f = string.IsNullOrWhiteSpace(first) ? "" : $"{first[0]}.";
        var m = string.IsNullOrWhiteSpace(middle) ? "" : $"{middle[0]}.";
        return $"{l} {f}{m}".Trim();
    }

    private static void ValidateApplicantReadyForSubmission(Domain.Entities.Application app, bool requireOcrConfirmation)
    {
        var a = app.Applicant;
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(a.LastName)) missing.Add("Фамилия");
        if (string.IsNullOrWhiteSpace(a.FirstName)) missing.Add("Имя");
        if (!a.BirthDate.HasValue) missing.Add("Дата рождения");
        if (string.IsNullOrWhiteSpace(a.Phone)) missing.Add("Телефон");
        if (string.IsNullOrWhiteSpace(a.Snils)) missing.Add("СНИЛС");
        if (!a.EducationBase.HasValue) missing.Add("База образования (9/11 кл.)");
        if (!a.AverageCertificateScore.HasValue) missing.Add("Средний балл аттестата");

        if (missing.Count > 0)
            throw new ApiException(400, $"Заполните обязательные поля анкеты перед отправкой: {string.Join(", ", missing)}.", "incomplete_profile");

        var hasPassport = app.Documents.Any(d => d.DocumentType == DocumentType.Passport);
        var hasCertificate = app.Documents.Any(d => d.DocumentType == DocumentType.Certificate);
        if (!hasPassport || !hasCertificate)
            throw new ApiException(400, "Перед отправкой необходимо прикрепить скан/PDF паспорта и аттестата.", "missing_required_documents");

        if (app.Program.RequiresMedicalCertificate && !app.Documents.Any(d => d.DocumentType == DocumentType.Medical086u))
            throw new ApiException(400, "Для выбранной специальности требуется прикрепить медицинскую справку формы 086/у.", "missing_medical_certificate");

        if (requireOcrConfirmation && app.Documents.Any(d => d.RecognizedData != null && !d.RecognizedData.IsConfirmed))
            throw new ApiException(400, "Подтвердите или скорректируйте результаты OCR-распознавания документов перед отправкой заявления.", "ocr_confirmation_required");
    }
}
