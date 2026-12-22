using Admissions.Api.Extensions;
using Admissions.Api.Services;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Students;
using Admissions.Application.Interfaces;
using Admissions.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class StudentsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly GroupEnrollmentService _enrollmentService;

    public StudentsController(IAdmissionsDbContext db, IPasswordHasher hasher, GroupEnrollmentService enrollmentService)
    {
        _db = db;
        _hasher = hasher;
        _enrollmentService = enrollmentService;
    }

    /// <summary>
    /// Проверка логина и пароля пользователя: подтверждает, что он является студентом (IsStudent = true), возвращает ID, ФИО и проживание в общежитии.
    /// </summary>
    [HttpPost("verify-dormitory")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(StudentDormitoryCheckDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<StudentDormitoryCheckDto>> VerifyStudentDormitory(
        [FromBody] VerifyStudentDormitoryRequestDto request,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Applicant)
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user == null || !_hasher.Verify(request.Password, user.PasswordHash))
            throw new ApiException(401, "Неверный логин (email) или пароль.", "invalid_credentials");

        if (!user.IsActive)
            throw new ApiException(403, "Учётная запись деактивирована.", "account_disabled");

        if (user.Applicant == null || !user.Applicant.IsStudent)
            throw new ApiException(403, "Пользователь не зачислен в студенты (IsStudent = false).", "not_a_student");

        var fullName = DomainMappers.FormatFullName(
            user.Applicant.LastName,
            user.Applicant.FirstName,
            user.Applicant.MiddleName,
            user.Email);

        return Ok(new StudentDormitoryCheckDto
        {
            Id = user.Applicant.Id,
            FullName = fullName,
            LivesInDormitory = user.Applicant.LivesInDormitory
        });
    }

    /// <summary>
    /// Получение списка всех зачисленных студентов (Applicants с флагом IsStudent = true).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<StudentListItemDto>>> GetAllStudents(CancellationToken ct)
    {
        return Ok(await LoadStudentsAsync(dormitoryOnly: false, ct));
    }

    /// <summary>
    /// Получение списка всех студентов, проживающих в общежитии (IsStudent = true и LivesInDormitory = true).
    /// </summary>
    [HttpGet("dormitory")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<StudentListItemDto>>> GetDormitoryStudents(CancellationToken ct)
    {
        return Ok(await LoadStudentsAsync(dormitoryOnly: true, ct));
    }

    /// <summary>
    /// Получение ФИО студента по ID (абитуриента с флагом IsStudent = true).
    /// </summary>
    [HttpGet("{id:int}/full-name")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(StudentFullNameDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentFullNameDto>> GetStudentFullName(int id, CancellationToken ct)
    {
        var applicant = await _db.Applicants
            .Include(a => a.User)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Студент / абитуриент с указанным ID не найден.", "student_not_found");

        if (!applicant.IsStudent)
            throw new ApiException(403, "Абитуриент ещё не зачислен в студенты (IsStudent = false).", "not_a_student");

        return Ok(new StudentFullNameDto
        {
            Id = applicant.Id,
            LastName = applicant.LastName,
            FirstName = applicant.FirstName,
            MiddleName = applicant.MiddleName,
            FullName = DomainMappers.FormatFullName(
                applicant.LastName,
                applicant.FirstName,
                applicant.MiddleName,
                applicant.User.Email)
        });
    }

    /// <summary>
    /// Получение ID и названия учебной группы по ID студента (абитуриента с флагом IsStudent = true).
    /// </summary>
    [HttpGet("{id:int}/group")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(StudentGroupLookupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentGroupLookupDto>> GetGroupByStudentId(int id, CancellationToken ct)
    {
        var applicant = await _db.Applicants
            .Include(a => a.Enrollments).ThenInclude(e => e.Group!).ThenInclude(g => g.Subject)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Студент / абитуриент с указанным ID не найден.", "student_not_found");

        if (!applicant.IsStudent)
            throw new ApiException(403, "Абитуриент ещё не зачислен в студенты (IsStudent = false).", "not_a_student");

        var enrollment = applicant.Enrollments
            .Where(e => e.Status == EnrollmentStatus.Enrolled && e.Group != null)
            .OrderByDescending(e => e.UpdatedAt)
            .FirstOrDefault()
            ?? throw new ApiException(404, "У данного студента ещё не назначена учебная группа.", "group_not_assigned");

        var group = enrollment.Group!;
        return Ok(new StudentGroupLookupDto
        {
            StudentId = applicant.Id,
            GroupId = group.Id,
            GroupName = group.Name,
            SubjectCode = group.Subject.Code,
            SubjectName = group.Subject.Name,
            AdmissionYear = group.AdmissionYear,
            Course = group.Course
        });
    }

    /// <summary>
    /// Ручное изменение флага проживания в общежитии (LivesInDormitory) у студента (сотрудник/админ).
    /// </summary>
    [HttpPatch("{id:int}/dormitory")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(StudentListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentListItemDto>> SetDormitoryFlag(
        int id,
        [FromBody] UpdateStudentDormitoryFlagDto request,
        CancellationToken ct)
    {
        var applicant = await _db.Applicants
            .Include(a => a.User)
            .Include(a => a.Enrollments).ThenInclude(e => e.Group)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new ApiException(404, "Запись абитуриента/студента не найдена.", "student_not_found");

        if (request.LivesInDormitory && !applicant.IsStudent)
            throw new ApiException(400, "Флаг проживания в общежитии можно установить только зачисленному студенту (IsStudent = true).", "not_a_student");

        applicant.LivesInDormitory = request.LivesInDormitory;
        applicant.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var group = applicant.Enrollments
            .Where(e => e.Status == EnrollmentStatus.Enrolled && e.Group != null)
            .OrderByDescending(e => e.UpdatedAt)
            .Select(e => e.Group!)
            .FirstOrDefault();

        return Ok(new StudentListItemDto
        {
            Id = applicant.Id,
            UserId = applicant.UserId,
            FullName = DomainMappers.FormatFullName(applicant.LastName, applicant.FirstName, applicant.MiddleName, applicant.User.Email),
            Email = applicant.User.Email,
            Phone = applicant.Phone,
            IsStudent = applicant.IsStudent,
            LivesInDormitory = applicant.LivesInDormitory,
            GroupId = group?.Id,
            GroupName = group?.Name
        });
    }

    /// <summary>
    /// Получение списка всех абитуриентов и студентов (кандидатов для зачисления/перевода в учебную группу).
    /// </summary>
    [HttpGet("candidates")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentListItemDto>>> GetAllCandidates(CancellationToken ct)
    {
        return Ok(await LoadApplicantsAsync(studentsOnly: false, dormitoryOnly: false, ct));
    }

    /// <summary>
    /// Прямое зачисление или перевод студента/абитуриента в выбранную учебную группу.
    /// </summary>
    [HttpPut("{id:int}/group")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(StudentListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentListItemDto>> AssignGroup(
        int id,
        [FromBody] AssignStudentGroupRequestDto request,
        CancellationToken ct)
    {
        var dto = await _enrollmentService.EnrollApplicantToGroupAsync(
            id,
            request.GroupId,
            User.GetUserId(),
            User.GetDisplayName(),
            request.Comment,
            ct);
        return Ok(dto);
    }

    private Task<IReadOnlyList<StudentListItemDto>> LoadStudentsAsync(bool dormitoryOnly, CancellationToken ct) =>
        LoadApplicantsAsync(studentsOnly: true, dormitoryOnly, ct);

    private async Task<IReadOnlyList<StudentListItemDto>> LoadApplicantsAsync(bool studentsOnly, bool dormitoryOnly, CancellationToken ct)
    {
        var query = _db.Applicants
            .Include(a => a.User)
            .Include(a => a.Enrollments).ThenInclude(e => e.Group)
            .AsQueryable();

        if (studentsOnly)
            query = query.Where(a => a.IsStudent);

        if (dormitoryOnly)
            query = query.Where(a => a.LivesInDormitory);

        var list = await query
            .OrderBy(a => a.LastName)
            .ThenBy(a => a.FirstName)
            .ToListAsync(ct);

        return list.Select(a =>
        {
            var group = a.Enrollments
                .Where(e => e.Status == EnrollmentStatus.Enrolled && e.Group != null)
                .OrderByDescending(e => e.UpdatedAt)
                .Select(e => e.Group!)
                .FirstOrDefault();

            return new StudentListItemDto
            {
                Id = a.Id,
                UserId = a.UserId,
                FullName = DomainMappers.FormatFullName(a.LastName, a.FirstName, a.MiddleName, a.User.Email),
                Email = a.User.Email,
                Phone = a.Phone,
                IsStudent = a.IsStudent,
                LivesInDormitory = a.LivesInDormitory,
                GroupId = group?.Id,
                GroupName = group?.Name
            };
        }).ToList();
    }
}
