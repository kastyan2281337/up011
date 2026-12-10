using Admissions.Application.Common;
using Admissions.Application.DTOs.Catalog;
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
public class ProgramsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public ProgramsController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение списка специальностей СПО с фильтрацией по организации, базе, форме и основе обучения.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProgramDto>>> GetAll(
        [FromQuery] Guid? organizationId,
        [FromQuery] EducationBase? baseEducation,
        [FromQuery] EducationForm? educationForm,
        [FromQuery] EducationBasis? educationBasis,
        [FromQuery] string? search,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var query = _db.Programs.Include(p => p.Organization).AsQueryable();

        if (!includeInactive)
            query = query.Where(p => p.IsActive && p.Organization.IsActive);

        if (organizationId.HasValue)
            query = query.Where(p => p.OrganizationId == organizationId.Value);

        if (baseEducation.HasValue)
            query = query.Where(p => p.BaseEducation == baseEducation.Value);

        if (educationForm.HasValue)
            query = query.Where(p => p.EducationForm == educationForm.Value);

        if (educationBasis.HasValue)
            query = query.Where(p => p.EducationBasis == educationBasis.Value);

        var programs = await query
            .OrderBy(p => p.Code)
            .ThenBy(p => p.BaseEducation)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            programs = programs.Where(p =>
                p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Organization.ShortName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Organization.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return Ok(programs.Select(MapToDto).ToList());
    }

    /// <summary>
    /// Получение детальной информации о специальности по идентификатору.
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProgramDto>> GetById(Guid id, CancellationToken ct)
    {
        var p = await _db.Programs.Include(x => x.Organization).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Специальность не найдена.", "program_not_found");

        return Ok(MapToDto(p));
    }

    /// <summary>
    /// Создание новой специальности СПО (только администратор).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProgramDto>> Create([FromBody] UpsertProgramRequestDto request, CancellationToken ct)
    {
        var org = await _db.EducationalOrganizations.FirstOrDefaultAsync(o => o.Id == request.OrganizationId, ct)
            ?? throw new ApiException(404, "Выбранная организация не найдена.", "organization_not_found");

        var entity = new StudyProgram
        {
            Id = Guid.NewGuid(),
            OrganizationId = org.Id,
            Name = request.Name.Trim(),
            Code = request.Code.Trim(),
            EducationLevel = string.IsNullOrWhiteSpace(request.EducationLevel) ? "СПО" : request.EducationLevel.Trim(),
            BaseEducation = request.BaseEducation,
            EducationForm = request.EducationForm,
            EducationBasis = request.EducationBasis,
            DurationMonths = request.DurationMonths,
            BudgetSeats = request.BudgetSeats,
            PaidSeats = request.PaidSeats,
            RequiresMedicalCertificate = request.RequiresMedicalCertificate,
            RequiresEntranceTest = request.RequiresEntranceTest,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = request.IsActive,
            Organization = org
        };

        _db.Programs.Add(entity);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, MapToDto(entity));
    }

    /// <summary>
    /// Обновление параметров специальности СПО (только администратор).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProgramDto>> Update(Guid id, [FromBody] UpsertProgramRequestDto request, CancellationToken ct)
    {
        var entity = await _db.Programs.Include(x => x.Organization).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Специальность не найдена.", "program_not_found");

        var org = await _db.EducationalOrganizations.FirstOrDefaultAsync(o => o.Id == request.OrganizationId, ct)
            ?? throw new ApiException(404, "Выбранная организация не найдена.", "organization_not_found");

        entity.OrganizationId = org.Id;
        entity.Organization = org;
        entity.Name = request.Name.Trim();
        entity.Code = request.Code.Trim();
        entity.EducationLevel = string.IsNullOrWhiteSpace(request.EducationLevel) ? "СПО" : request.EducationLevel.Trim();
        entity.BaseEducation = request.BaseEducation;
        entity.EducationForm = request.EducationForm;
        entity.EducationBasis = request.EducationBasis;
        entity.DurationMonths = request.DurationMonths;
        entity.BudgetSeats = request.BudgetSeats;
        entity.PaidSeats = request.PaidSeats;
        entity.RequiresMedicalCertificate = request.RequiresMedicalCertificate;
        entity.RequiresEntranceTest = request.RequiresEntranceTest;
        entity.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);
        return Ok(MapToDto(entity));
    }

    /// <summary>
    /// Удаление специальности СПО (только администратор, если по ней нет заявлений).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var entity = await _db.Programs.Include(p => p.Applications).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Специальность не найдена.", "program_not_found");

        if (entity.Applications.Count > 0)
            throw new ApiException(409, "Невозможно удалить специальность, по которой уже поданы заявления.", "program_in_use");

        _db.Programs.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static ProgramDto MapToDto(StudyProgram p) => new()
    {
        Id = p.Id,
        OrganizationId = p.OrganizationId,
        OrganizationName = p.Organization.Name,
        OrganizationShortName = p.Organization.ShortName,
        Name = p.Name,
        Code = p.Code,
        EducationLevel = p.EducationLevel,
        BaseEducation = p.BaseEducation,
        EducationForm = p.EducationForm,
        EducationBasis = p.EducationBasis,
        DurationMonths = p.DurationMonths,
        BudgetSeats = p.BudgetSeats,
        PaidSeats = p.PaidSeats,
        RequiresMedicalCertificate = p.RequiresMedicalCertificate,
        RequiresEntranceTest = p.RequiresEntranceTest,
        Description = p.Description,
        IsActive = p.IsActive
    };
}
