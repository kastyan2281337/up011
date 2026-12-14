using Admissions.Api.Extensions;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Students;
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
public class DormitoryController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public DormitoryController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение своих заявок на общежитие (для абитуриента/студента).
    /// </summary>
    [HttpGet("my")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(IReadOnlyList<DormitoryRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DormitoryRequestDto>>> GetMyRequests(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var applicant = await _db.Applicants
            .Include(a => a.User)
            .Include(a => a.Enrollments).ThenInclude(e => e.Group)
            .FirstOrDefaultAsync(a => a.UserId == userId, ct)
            ?? throw new ApiException(404, "Профиль не найден.", "applicant_not_found");

        var requests = await _db.DormitoryRequests
            .Where(r => r.ApplicantId == applicant.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        var groupName = ResolveGroupName(applicant);
        return Ok(requests.Select(r => MapDto(r, applicant, groupName)).ToList());
    }

    /// <summary>
    /// Подача формы на получение места в общежитии.
    /// </summary>
    [HttpPost("requests")]
    [Authorize(Roles = "Applicant")]
    [ProducesResponseType(typeof(DormitoryRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DormitoryRequestDto>> CreateRequest(
        [FromBody] CreateDormitoryRequestDto request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var applicant = await _db.Applicants
            .Include(a => a.User)
            .Include(a => a.Enrollments).ThenInclude(e => e.Group)
            .Include(a => a.DormitoryRequests)
            .FirstOrDefaultAsync(a => a.UserId == userId, ct)
            ?? throw new ApiException(404, "Профиль не найден.", "applicant_not_found");

        if (applicant.DormitoryRequests.Any(r => r.Status == DormitoryRequestStatus.Pending))
            throw new ApiException(409, "У вас уже есть заявка на общежитие на рассмотрении.", "dormitory_request_pending");

        var entity = new DormitoryRequest
        {
            ApplicantId = applicant.Id,
            PreferredRoomType = request.PreferredRoomType.Trim(),
            HasBenefit = request.HasBenefit,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            Status = DormitoryRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.DormitoryRequests.Add(entity);
        await _db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, MapDto(entity, applicant, ResolveGroupName(applicant)));
    }

    /// <summary>
    /// Получение всех заявок на получение места в общежитии (сотрудник приёмной комиссии и администратор).
    /// </summary>
    [HttpGet("requests")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<DormitoryRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DormitoryRequestDto>>> GetAllRequests(
        [FromQuery] DormitoryRequestStatus? status,
        CancellationToken ct)
    {
        var query = _db.DormitoryRequests
            .Include(r => r.Applicant).ThenInclude(a => a.User)
            .Include(r => r.Applicant).ThenInclude(a => a.Enrollments).ThenInclude(e => e.Group)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        var list = await query
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        return Ok(list.Select(r => MapDto(r, r.Applicant, ResolveGroupName(r.Applicant))).ToList());
    }

    /// <summary>
    /// Рассмотрение заявки на общежитие (при одобрении у студента с IsStudent=true выставляется LivesInDormitory=true).
    /// </summary>
    [HttpPatch("requests/{id:int}/status")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(DormitoryRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DormitoryRequestDto>> ReviewRequest(
        int id,
        [FromBody] ReviewDormitoryRequestDto request,
        CancellationToken ct)
    {
        var actorId = User.GetUserId();
        var entity = await _db.DormitoryRequests
            .Include(r => r.Applicant).ThenInclude(a => a.User)
            .Include(r => r.Applicant).ThenInclude(a => a.Enrollments).ThenInclude(e => e.Group)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new ApiException(404, "Заявка на общежитие не найдена.", "dormitory_request_not_found");

        if (request.Status == DormitoryRequestStatus.Rejected && string.IsNullOrWhiteSpace(request.ReviewComment))
            throw new ApiException(400, "При отклонении заявки на общежитие укажите комментарий.", "comment_required");

        entity.Status = request.Status;
        entity.ReviewedByUserId = actorId;
        entity.ReviewComment = string.IsNullOrWhiteSpace(request.ReviewComment) ? null : request.ReviewComment.Trim();
        entity.UpdatedAt = DateTime.UtcNow;

        if (request.Status == DormitoryRequestStatus.Approved)
        {
            var shouldLive = request.SetLivesInDormitory ?? true;
            if (entity.Applicant.IsStudent)
            {
                entity.Applicant.LivesInDormitory = shouldLive;
                entity.Applicant.UpdatedAt = DateTime.UtcNow;
            }
        }
        else if (request.Status == DormitoryRequestStatus.Rejected && request.SetLivesInDormitory == false)
        {
            entity.Applicant.LivesInDormitory = false;
            entity.Applicant.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(MapDto(entity, entity.Applicant, ResolveGroupName(entity.Applicant)));
    }

    private static string? ResolveGroupName(Applicant a) =>
        a.Enrollments
            .Where(e => e.Status == EnrollmentStatus.Enrolled && e.Group != null)
            .OrderByDescending(e => e.UpdatedAt)
            .Select(e => e.Group!.Name)
            .FirstOrDefault();

    private static DormitoryRequestDto MapDto(DormitoryRequest r, Applicant a, string? groupName) => new()
    {
        Id = r.Id,
        ApplicantId = a.Id,
        ApplicantFullName = DomainMappers.FormatFullName(a.LastName, a.FirstName, a.MiddleName, a.User.Email),
        ApplicantEmail = a.User.Email,
        IsStudent = a.IsStudent,
        LivesInDormitory = a.LivesInDormitory,
        GroupName = groupName,
        PreferredRoomType = r.PreferredRoomType,
        HasBenefit = r.HasBenefit,
        Comment = r.Comment,
        Status = r.Status,
        ReviewComment = r.ReviewComment,
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt
    };
}
