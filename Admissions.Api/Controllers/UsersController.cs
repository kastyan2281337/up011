using Admissions.Application.Common;
using Admissions.Application.DTOs.Admin;
using Admissions.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class UsersController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public UsersController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение списка всех пользователей с хэшем пароля (доступно сотруднику, администратору и по неистекающему API-токену).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(IReadOnlyList<UserWithPasswordHashDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<UserWithPasswordHashDto>>> GetAllUsers(CancellationToken ct)
    {
        var users = await _db.Users
            .Include(u => u.Applicant)
            .Include(u => u.Employee)
            .OrderBy(u => u.Id)
            .ToListAsync(ct);

        var result = users.Select(u => new UserWithPasswordHashDto
        {
            Id = u.Id,
            Email = u.Email,
            PasswordHash = u.PasswordHash,
            Role = u.Role,
            IsActive = u.IsActive,
            EmailConfirmed = u.EmailConfirmed,
            CreatedAt = u.CreatedAt,
            FullName = u.Employee != null
                ? u.Employee.FullName
                : u.Applicant != null
                    ? DomainMappers.FormatFullName(u.Applicant.LastName, u.Applicant.FirstName, u.Applicant.MiddleName, u.Email)
                    : u.Email,
            IsStudent = u.Applicant?.IsStudent,
            LivesInDormitory = u.Applicant?.LivesInDormitory
        }).ToList();

        return Ok(result);
    }
}
