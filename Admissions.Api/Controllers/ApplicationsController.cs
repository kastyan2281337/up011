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
        var apps = await IncludeApplicationsQuery()
            .Where(a => a.Applicant.UserId == userId)
            .OrderBy(a => a.Priority)
            .ThenBy(a => a.CreatedAt)
            .ToListAsync(ct);

        return Ok(apps.Select(DomainMappers.ToListItemDto).ToList());
    }

    /// <summary>
    /// Таблица статусов заявлений и зачисления (Абитуриент, Программа, Статус: Подано/Принято/Отказ/Поступил, Группа).
    /// </summary>
    [HttpGet("enrollments")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<ApplicationEnrollmentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ApplicationEnrollmentDto>>> GetEnrollments(
        [FromQuery] EnrollmentStatus? status,
        [FromQuery] int? subjectId,
        [FromQuery] int? groupId,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var query = _db.ApplicationEnrollments
            .Include(e => e.Applicant).ThenInclude(a => a.User)
            .Include(e => e.Program).ThenInclude(p => p.Subject)
            .Include(e => e.Group)
            .AsQueryable();

        if (role == UserRole.Applicant)
            query = query.Where(e => e.Applicant.UserId == userId);

        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);

        if (subjectId.HasValue)
            query = query.Where(e => e.Program.SubjectId == subjectId.Value);

        if (groupId.HasValue)
            query = query.Where(e => e.GroupId == groupId.Value);

        var list = await query
            .OrderByDescending(e => e.UpdatedAt)
            .ToListAsync(ct);

        return Ok(list.Select(DomainMappers.ToEnrollmentDto).ToList());
    }

    /// <summary>
    /// Создание нового заявления (черновика) на выбранную образовательную программу СПО.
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
            .Include(a => a.DocumentsData).ThenInclude(d => d!.StudyBase)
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
            throw new ApiException(409, "Вы уже создали заявление на эту программу.", "duplicate_program_application");

        var program = await _db.Programs
            .Include(p => p.Organization)
            .Include(p => p.Subject)
            .Include(p => p.EducationLevel)
            .Include(p => p.StudyBase)
            .Include(p => p.EducationForm)
            .Include(p => p.EducationBasis)
            .FirstOrDefaultAsync(p => p.Id == request.ProgramId && p.IsActive && p.Organization.IsActive, ct)
            ?? throw new ApiException(404, "Выбранная программа не найдена или неактивна.", "program_not_found");

        var priority = request.Priority ?? (applicant.Applications.Count == 0
            ? 1
            : applicant.Applications.Max(a => a.Priority) + 1);

        var entity = new Domain.Entities.Application
        {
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
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(ApplicationListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApplicationListItemDto>> Update(
        int id,
        [FromBody] UpdateApplicationRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var app = await IncludeApplicationsQuery().FirstOrDefaultAsync(a => a.Id == id, ct)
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
    /// Отправка заявления в приёмную комиссию (фиксирует статус «Подано» в ApplicationEnrollments).
    /// </summary>
    [HttpPost("{id:int}/submit")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(ApplicationListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApplicationListItemDto>> Submit(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var app = await IncludeApplicationsQuery()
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

        await SyncEnrollmentAsync(app, EnrollmentStatus.Submitted, null, ct);

        _db.ApplicationHistory.Add(new ApplicationHistory
        {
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
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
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
        var q = IncludeApplicationsQuery();

        if (query.ProgramId.HasValue)
            q = q.Where(a => a.ProgramId == query.ProgramId.Value);

        if (query.OrganizationId.HasValue)
            q = q.Where(a => a.Program.OrganizationId == query.OrganizationId.Value);

        if (query.Status.HasValue)
            q = q.Where(a => a.Status == query.Status.Value);

        if (query.BaseEducation.HasValue)
            q = q.Where(a => a.Program.StudyBase.Code == query.BaseEducation.Value);

        if (query.EducationBasis.HasValue)
            q = q.Where(a => a.Program.EducationBasis.Code == query.EducationBasis.Value);

        if (query.OriginalSubmitted.HasValue)
            q = q.Where(a => a.OriginalSubmitted == query.OriginalSubmitted.Value);

        var desc = query.SortDir.Equals("desc", StringComparison.OrdinalIgnoreCase);
        q = query.SortBy.ToLowerInvariant() switch
        {
            "applicantname" => desc
                ? q.OrderByDescending(a => a.Applicant.LastName).ThenByDescending(a => a.Applicant.FirstName)
                : q.OrderBy(a => a.Applicant.LastName).ThenBy(a => a.Applicant.FirstName),
            "score" => desc
                ? q.OrderByDescending(a => a.Applicant.DocumentsData != null ? a.Applicant.DocumentsData.AverageCertificateScore ?? 0m : 0m)
                : q.OrderBy(a => a.Applicant.DocumentsData != null ? a.Applicant.DocumentsData.AverageCertificateScore ?? 0m : 0m),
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
            var term = query.Search.Trim();
            var allFiltered = await q.ToListAsync(ct);
            var matched = allFiltered.Where(a =>
                (!string.IsNullOrEmpty(a.Applicant.LastName) && a.Applicant.LastName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(a.Applicant.FirstName) && a.Applicant.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(a.Applicant.MiddleName) && a.Applicant.MiddleName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                a.Applicant.User.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(a.Applicant.DocumentsData?.Snils) && a.Applicant.DocumentsData.Snils.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                a.Program.Subject.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Program.Subject.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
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
    /// Детальный просмотр заявления, анкеты абитуриента, прикреплённых документов, OCR-данных, группы зачисления и истории статусов.
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(ApplicationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApplicationDetailDto>> GetById(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var app = await IncludeApplicationsQuery()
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
    /// Изменение статуса заявления (в т.ч. «Поступил» с назначением группы и обновлением Applicants.IsStudent).
    /// </summary>
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(ApplicationListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApplicationListItemDto>> ChangeStatus(
        int id,
        [FromBody] ChangeApplicationStatusRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var actor = await _db.Users.Include(u => u.Employee).FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new ApiException(401, "Пользователь не найден.", "unauthorized");

        var app = await IncludeApplicationsQuery().FirstOrDefaultAsync(a => a.Id == id, ct)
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

        if (request.NewStatus != ApplicationStatus.Draft || app.Enrollment != null)
        {
            var enrollmentStatus = DomainMappers.MapToEnrollmentStatus(request.NewStatus);
            await SyncEnrollmentAsync(app, enrollmentStatus, request.GroupId, ct);
        }

        var actorName = actor.Employee?.FullName ?? actor.Email;
        _db.ApplicationHistory.Add(new ApplicationHistory
        {
            ApplicationId = app.Id,
            OldStatus = oldStatus,
            NewStatus = request.NewStatus,
            ChangedBy = actor.Id,
            ChangedByName = actorName,
            ChangedAt = DateTime.UtcNow,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim()
        });

        await _db.SaveChangesAsync(ct);
        await UpdateApplicantStudentFlagAsync(app.ApplicantId, ct);

        return Ok(DomainMappers.ToListItemDto(app));
    }

    /// <summary>
    /// Обновление статуса в таблице зачисления (Подано / Принято / Отказ / Поступил) и назначение учебной группы.
    /// </summary>
    [HttpPatch("{id:int}/enrollment")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(ApplicationEnrollmentDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApplicationEnrollmentDto>> UpdateEnrollment(
        int id,
        [FromBody] UpdateEnrollmentRequestDto request,
        CancellationToken ct)
    {
        var mappedAppStatus = request.Status switch
        {
            EnrollmentStatus.Accepted => ApplicationStatus.Accepted,
            EnrollmentStatus.Rejected => ApplicationStatus.Rejected,
            EnrollmentStatus.Enrolled => ApplicationStatus.Enrolled,
            _ => ApplicationStatus.Submitted
        };

        await ChangeStatus(id, new ChangeApplicationStatusRequestDto
        {
            NewStatus = mappedAppStatus,
            GroupId = request.GroupId,
            Comment = request.Comment
        }, ct);

        var enrollment = await _db.ApplicationEnrollments
            .Include(e => e.Applicant).ThenInclude(a => a.User)
            .Include(e => e.Program).ThenInclude(p => p.Subject)
            .Include(e => e.Group)
            .FirstAsync(e => e.ApplicationId == id, ct);

        return Ok(DomainMappers.ToEnrollmentDto(enrollment));
    }

    /// <summary>
    /// Конкурсный рейтинг абитуриентов СПО (сортировка: оригинал аттестата → средний балл аттестата → приоритет → дата подачи).
    /// </summary>
    [HttpGet("ranking")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<CompetitiveRankingItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CompetitiveRankingItemDto>>> GetRanking(
        [FromQuery] int? programId,
        [FromQuery] EducationBasis? educationBasis,
        [FromQuery] bool originalOnly = false,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var q = IncludeApplicationsQuery()
            .Where(a => a.Status != ApplicationStatus.Draft && a.Status != ApplicationStatus.Rejected);

        if (programId.HasValue)
            q = q.Where(a => a.ProgramId == programId.Value);

        if (educationBasis.HasValue)
            q = q.Where(a => a.Program.EducationBasis.Code == educationBasis.Value);

        if (originalOnly)
            q = q.Where(a => a.OriginalSubmitted);

        var apps = await q
            .OrderByDescending(a => a.OriginalSubmitted)
            .ThenByDescending(a => a.Applicant.DocumentsData != null ? a.Applicant.DocumentsData.AverageCertificateScore ?? 0m : 0m)
            .ThenBy(a => a.Priority)
            .ThenBy(a => a.SubmittedAt ?? a.CreatedAt)
            .ToListAsync(ct);

        var result = new List<CompetitiveRankingItemDto>(apps.Count);
        for (var i = 0; i < apps.Count; i++)
        {
            var a = apps[i];
            var isSelf = a.Applicant.UserId == userId;
            var fullName = DomainMappers.FormatFullName(a.Applicant.LastName, a.Applicant.FirstName, a.Applicant.MiddleName, a.Applicant.User.Email);
            var snils = a.Applicant.DocumentsData?.Snils;

            var displayName = role != UserRole.Applicant || isSelf
                ? fullName
                : AnonymizeName(a.Applicant.LastName, a.Applicant.FirstName, a.Applicant.MiddleName);

            result.Add(new CompetitiveRankingItemDto
            {
                Rank = i + 1,
                ApplicationId = a.Id,
                ApplicantId = a.ApplicantId,
                ApplicantDisplay = displayName,
                SnilsMasked = role != UserRole.Applicant ? snils : DomainMappers.MaskSnils(snils),
                ProgramId = a.ProgramId,
                ProgramCode = a.Program.Subject.Code,
                ProgramName = a.Program.Subject.Name,
                EducationBasis = a.Program.EducationBasis.Code,
                Priority = a.Priority,
                AverageCertificateScore = a.Applicant.DocumentsData?.AverageCertificateScore ?? 0m,
                OriginalSubmitted = a.OriginalSubmitted,
                Status = a.Status,
                SubmittedAt = a.SubmittedAt,
                IsCurrentApplicant = isSelf
            });
        }

        return Ok(result);
    }

    private IQueryable<Domain.Entities.Application> IncludeApplicationsQuery() =>
        _db.Applications
            .Include(a => a.Applicant).ThenInclude(ap => ap.User)
            .Include(a => a.Applicant).ThenInclude(ap => ap.DocumentsData).ThenInclude(d => d!.StudyBase)
            .Include(a => a.Program).ThenInclude(p => p.Organization)
            .Include(a => a.Program).ThenInclude(p => p.Subject)
            .Include(a => a.Program).ThenInclude(p => p.EducationLevel)
            .Include(a => a.Program).ThenInclude(p => p.StudyBase)
            .Include(a => a.Program).ThenInclude(p => p.EducationForm)
            .Include(a => a.Program).ThenInclude(p => p.EducationBasis)
            .Include(a => a.Enrollment).ThenInclude(e => e!.Group)
            .Include(a => a.Documents);

    private async Task SyncEnrollmentAsync(
        Domain.Entities.Application app,
        EnrollmentStatus targetStatus,
        int? requestedGroupId,
        CancellationToken ct)
    {
        StudentGroup? resolvedGroup = null;
        if (targetStatus == EnrollmentStatus.Enrolled)
        {
            if (requestedGroupId.HasValue)
            {
                resolvedGroup = await _db.Groups.FirstOrDefaultAsync(g => g.Id == requestedGroupId.Value, ct)
                    ?? throw new ApiException(404, "Указанная учебная группа не найдена.", "group_not_found");

                if (resolvedGroup.SubjectId != app.Program.SubjectId)
                    throw new ApiException(400, "Выбранная группа относится к другой специальности.", "group_subject_mismatch");
            }
            else
            {
                resolvedGroup = await _db.Groups
                    .Where(g => g.SubjectId == app.Program.SubjectId)
                    .OrderBy(g => g.Course)
                    .ThenBy(g => g.Name)
                    .FirstOrDefaultAsync(ct);

                if (resolvedGroup == null)
                {
                    throw new ApiException(
                        400,
                        "Для этой специальности ещё не создана учебная группа. Создайте группу в справочнике или выберите группу вручную.",
                        "group_required_for_enrollment");
                }
            }
        }

        var enrollment = app.Enrollment ?? await _db.ApplicationEnrollments
            .Include(e => e.Group)
            .FirstOrDefaultAsync(e => e.ApplicationId == app.Id, ct);

        if (enrollment == null)
        {
            enrollment = new ApplicationEnrollment
            {
                ApplicationId = app.Id,
                ApplicantId = app.ApplicantId,
                ProgramId = app.ProgramId,
                Status = targetStatus,
                GroupId = resolvedGroup?.Id,
                Group = resolvedGroup,
                UpdatedAt = DateTime.UtcNow
            };
            _db.ApplicationEnrollments.Add(enrollment);
            app.Enrollment = enrollment;
        }
        else
        {
            enrollment.Status = targetStatus;
            enrollment.GroupId = resolvedGroup?.Id;
            enrollment.Group = resolvedGroup;
            enrollment.UpdatedAt = DateTime.UtcNow;
        }
    }

    private async Task UpdateApplicantStudentFlagAsync(int applicantId, CancellationToken ct)
    {
        var isEnrolledAnywhere = await _db.ApplicationEnrollments
            .AnyAsync(e => e.ApplicantId == applicantId && e.Status == EnrollmentStatus.Enrolled, ct);

        var applicant = await _db.Applicants
            .Include(a => a.DormitoryRequests)
            .FirstOrDefaultAsync(a => a.Id == applicantId, ct);
        if (applicant != null && applicant.IsStudent != isEnrolledAnywhere)
        {
            applicant.IsStudent = isEnrolledAnywhere;
            if (!isEnrolledAnywhere)
                applicant.LivesInDormitory = false;
            else if (applicant.DormitoryRequests.Any(r => r.Status == DormitoryRequestStatus.Approved))
                applicant.LivesInDormitory = true;
            applicant.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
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
        var d = a.DocumentsData;
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(a.LastName)) missing.Add("Фамилия");
        if (string.IsNullOrWhiteSpace(a.FirstName)) missing.Add("Имя");
        if (!a.BirthDate.HasValue) missing.Add("Дата рождения");
        if (string.IsNullOrWhiteSpace(a.Phone)) missing.Add("Телефон");
        if (string.IsNullOrWhiteSpace(d?.Snils)) missing.Add("СНИЛС");
        if (d?.StudyBaseId == null) missing.Add("База образования (9/11 кл.)");
        if (d?.AverageCertificateScore == null) missing.Add("Средний балл аттестата");

        if (missing.Count > 0)
            throw new ApiException(400, $"Заполните обязательные поля анкеты перед отправкой: {string.Join(", ", missing)}.", "incomplete_profile");

        var hasPassport = app.Documents.Any(doc => doc.DocumentType == DocumentType.Passport);
        var hasCertificate = app.Documents.Any(doc => doc.DocumentType == DocumentType.Certificate);
        if (!hasPassport || !hasCertificate)
            throw new ApiException(400, "Перед отправкой необходимо прикрепить скан/PDF паспорта и аттестата.", "missing_required_documents");

        if (app.Program.RequiresMedicalCertificate && !app.Documents.Any(doc => doc.DocumentType == DocumentType.Medical086u))
            throw new ApiException(400, "Для выбранной специальности требуется прикрепить медицинскую справку формы 086/у.", "missing_medical_certificate");

        if (requireOcrConfirmation && app.Documents.Any(doc => doc.RecognizedData != null && !doc.RecognizedData.IsConfirmed))
            throw new ApiException(400, "Подтвердите или скорректируйте результаты OCR-распознавания документов перед отправкой заявления.", "ocr_confirmation_required");
    }
}
