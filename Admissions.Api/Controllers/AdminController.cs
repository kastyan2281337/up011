using Admissions.Application.Common;
using Admissions.Application.DTOs.Admin;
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
public class AdminController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;
    private readonly IPasswordHasher _hasher;

    public AdminController(IAdmissionsDbContext db, IPasswordHasher hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    /// <summary>
    /// Получение сводной статистики приёма (включая зачисленных студентов, специальности и группы).
    /// </summary>
    [HttpGet("stats")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(AdminStatsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminStatsDto>> GetStats(CancellationToken ct)
    {
        var apps = await _db.Applications.ToListAsync(ct);
        var programs = await _db.Programs
            .Include(p => p.Subject)
            .OrderBy(p => p.Subject.Code)
            .ToListAsync(ct);

        var stats = new AdminStatsDto
        {
            TotalApplicants = await _db.Applicants.CountAsync(ct),
            TotalStudents = await _db.Applicants.CountAsync(a => a.IsStudent, ct),
            TotalDormitoryStudents = await _db.Applicants.CountAsync(a => a.IsStudent && a.LivesInDormitory, ct),
            PendingDormitoryRequests = await _db.DormitoryRequests.CountAsync(r => r.Status == DormitoryRequestStatus.Pending, ct),
            TotalApplications = apps.Count,
            DraftApplications = apps.Count(a => a.Status == ApplicationStatus.Draft),
            SubmittedApplications = apps.Count(a => a.Status == ApplicationStatus.Submitted),
            UnderReviewApplications = apps.Count(a => a.Status == ApplicationStatus.UnderReview),
            NeedsCorrectionApplications = apps.Count(a => a.Status == ApplicationStatus.NeedsCorrection),
            AcceptedApplications = apps.Count(a => a.Status == ApplicationStatus.Accepted),
            RejectedApplications = apps.Count(a => a.Status == ApplicationStatus.Rejected),
            EnrolledApplications = apps.Count(a => a.Status == ApplicationStatus.Enrolled),
            TotalOrganizations = await _db.EducationalOrganizations.CountAsync(ct),
            TotalPrograms = programs.Count,
            TotalSubjects = await _db.Subjects.CountAsync(ct),
            TotalGroups = await _db.Groups.CountAsync(ct),
            TotalDocuments = await _db.Documents.CountAsync(ct),
            ByProgram = programs.Select(p => new ProgramApplicationCountDto
            {
                ProgramId = p.Id,
                Code = p.Subject.Code,
                Name = p.Subject.Name,
                BudgetSeats = p.BudgetSeats,
                TotalCount = apps.Count(a => a.ProgramId == p.Id && a.Status != ApplicationStatus.Draft),
                AcceptedCount = apps.Count(a => a.ProgramId == p.Id && a.Status == ApplicationStatus.Accepted),
                EnrolledCount = apps.Count(a => a.ProgramId == p.Id && a.Status == ApplicationStatus.Enrolled)
            }).ToList()
        };

        return Ok(stats);
    }

    /// <summary>
    /// Список всех пользователей системы (абитуриенты, студенты, сотрудники, администраторы).
    /// </summary>
    [HttpGet("users")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<UserManagementDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserManagementDto>>> GetUsers(CancellationToken ct)
    {
        var users = await _db.Users
            .Include(u => u.Applicant).ThenInclude(a => a!.Applications)
            .Include(u => u.Employee)
            .OrderByDescending(u => u.CreatedAt)
            .ToListAsync(ct);

        var result = users.Select(u => new UserManagementDto
        {
            Id = u.Id,
            Email = u.Email,
            Role = u.Role,
            IsActive = u.IsActive,
            CreatedAt = u.CreatedAt,
            FullName = u.Employee != null
                ? u.Employee.FullName
                : u.Applicant != null
                    ? DomainMappers.FormatFullName(u.Applicant.LastName, u.Applicant.FirstName, u.Applicant.MiddleName, u.Email)
                    : u.Email,
            Position = u.Employee?.Position,
            Department = u.Employee?.Department,
            IsStudent = u.Applicant?.IsStudent,
            ApplicationsCount = u.Applicant?.Applications.Count ?? 0
        }).ToList();

        return Ok(result);
    }

    /// <summary>
    /// Создание учётной записи сотрудника приёмной комиссии или администратора (пароль хэшируется через PBKDF2).
    /// </summary>
    [HttpPost("employees")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(UserManagementDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserManagementDto>> CreateEmployee(
        [FromBody] CreateEmployeeRequestDto request,
        CancellationToken ct)
    {
        if (request.Role == UserRole.Applicant)
            throw new ApiException(400, "Для создания сотрудника выберите роль Officer или Admin.", "invalid_employee_role");

        var email = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ApiException(409, "Пользователь с таким email уже существует.", "email_exists");

        var user = new User
        {
            Email = email,
            PasswordHash = _hasher.Hash(request.Password),
            Role = request.Role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        var emp = new Employee
        {
            UserId = user.Id,
            FullName = request.FullName.Trim(),
            Position = string.IsNullOrWhiteSpace(request.Position) ? null : request.Position.Trim(),
            Department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim()
        };

        _db.Employees.Add(emp);
        await _db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, new UserManagementDto
        {
            Id = user.Id,
            Email = user.Email,
            Role = user.Role,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            FullName = emp.FullName,
            Position = emp.Position,
            Department = emp.Department,
            ApplicationsCount = 0
        });
    }

    /// <summary>
    /// Изменение статуса активности, роли или должности пользователя.
    /// </summary>
    [HttpPut("users/{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(UserManagementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserManagementDto>> UpdateUser(
        int id,
        [FromBody] UpdateUserRoleStatusDto request,
        CancellationToken ct)
    {
        var user = await _db.Users
            .Include(u => u.Employee)
            .Include(u => u.Applicant).ThenInclude(a => a!.Applications)
            .FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new ApiException(404, "Пользователь не найден.", "user_not_found");

        user.Role = request.Role;
        user.IsActive = request.IsActive;

        if (user.Employee != null)
        {
            if (!string.IsNullOrWhiteSpace(request.FullName)) user.Employee.FullName = request.FullName.Trim();
            user.Employee.Position = string.IsNullOrWhiteSpace(request.Position) ? null : request.Position.Trim();
            user.Employee.Department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        }
        else if (request.Role != UserRole.Applicant && !string.IsNullOrWhiteSpace(request.FullName))
        {
            user.Employee = new Employee
            {
                UserId = user.Id,
                FullName = request.FullName.Trim(),
                Position = request.Position?.Trim(),
                Department = request.Department?.Trim()
            };
            _db.Employees.Add(user.Employee);
        }

        await _db.SaveChangesAsync(ct);

        return Ok(new UserManagementDto
        {
            Id = user.Id,
            Email = user.Email,
            Role = user.Role,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            FullName = user.Employee?.FullName ??
                       (user.Applicant != null
                           ? DomainMappers.FormatFullName(user.Applicant.LastName, user.Applicant.FirstName, user.Applicant.MiddleName, user.Email)
                           : user.Email),
            Position = user.Employee?.Position,
            Department = user.Employee?.Department,
            IsStudent = user.Applicant?.IsStudent,
            ApplicationsCount = user.Applicant?.Applications.Count ?? 0
        });
    }

    /// <summary>
    /// Выдача прав администратора пользователю в 1 клик (активирует учётную запись и назначает роль Admin).
    /// </summary>
    [HttpPost("users/{id:int}/make-admin")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(UserManagementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserManagementDto>> MakeAdmin(int id, CancellationToken ct)
    {
        var user = await _db.Users
            .Include(u => u.Employee)
            .Include(u => u.Applicant).ThenInclude(a => a!.Applications)
            .FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new ApiException(404, "Пользователь не найден.", "user_not_found");

        user.Role = UserRole.Admin;
        user.IsActive = true;
        user.EmailConfirmed = true;

        if (user.Employee == null)
        {
            var fullName = user.Applicant != null
                ? DomainMappers.FormatFullName(user.Applicant.LastName, user.Applicant.FirstName, user.Applicant.MiddleName, user.Email)
                : user.Email;

            user.Employee = new Employee
            {
                UserId = user.Id,
                FullName = fullName,
                Position = "Администратор",
                Department = "Приёмная комиссия"
            };
            _db.Employees.Add(user.Employee);
        }

        await _db.SaveChangesAsync(ct);

        return Ok(new UserManagementDto
        {
            Id = user.Id,
            Email = user.Email,
            Role = user.Role,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            FullName = user.Employee.FullName,
            Position = user.Employee.Position,
            Department = user.Employee.Department,
            IsStudent = user.Applicant?.IsStudent,
            ApplicationsCount = user.Applicant?.Applications.Count ?? 0
        });
    }

    /// <summary>
    /// Получение текущих параметров приёмной кампании.
    /// </summary>
    [HttpGet("settings")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SystemSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemSettingsDto>> GetSettings(CancellationToken ct)
    {
        var setting = await _db.SystemSettings.FirstOrDefaultAsync(ct)
            ?? new SystemSetting();

        return Ok(new SystemSettingsDto
        {
            Id = setting.Id,
            CampaignName = setting.CampaignName,
            IsAdmissionOpen = setting.IsAdmissionOpen,
            MaxApplicationsPerApplicant = setting.MaxApplicationsPerApplicant,
            ReceptionDeadline = setting.ReceptionDeadline,
            RequireOcrConfirmationBeforeSubmit = setting.RequireOcrConfirmationBeforeSubmit,
            UpdatedAt = setting.UpdatedAt
        });
    }

    /// <summary>
    /// Обновление системных настроек приёмной кампании (только администратор).
    /// </summary>
    [HttpPut("settings")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(SystemSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemSettingsDto>> UpdateSettings(
        [FromBody] SystemSettingsDto request,
        CancellationToken ct)
    {
        var setting = await _db.SystemSettings.FirstOrDefaultAsync(ct);
        if (setting == null)
        {
            setting = new SystemSetting();
            _db.SystemSettings.Add(setting);
        }

        setting.CampaignName = request.CampaignName.Trim();
        setting.IsAdmissionOpen = request.IsAdmissionOpen;
        setting.MaxApplicationsPerApplicant = request.MaxApplicationsPerApplicant;
        setting.ReceptionDeadline = request.ReceptionDeadline;
        setting.RequireOcrConfirmationBeforeSubmit = request.RequireOcrConfirmationBeforeSubmit;
        setting.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return Ok(new SystemSettingsDto
        {
            Id = setting.Id,
            CampaignName = setting.CampaignName,
            IsAdmissionOpen = setting.IsAdmissionOpen,
            MaxApplicationsPerApplicant = setting.MaxApplicationsPerApplicant,
            ReceptionDeadline = setting.ReceptionDeadline,
            RequireOcrConfirmationBeforeSubmit = setting.RequireOcrConfirmationBeforeSubmit,
            UpdatedAt = setting.UpdatedAt
        });
    }
}
