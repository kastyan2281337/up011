using Admissions.Application.Common;
using Admissions.Application.DTOs.Catalog;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class OrganizationsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public OrganizationsController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение списка образовательных организаций (колледжей).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<OrganizationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OrganizationDto>>> GetAll([FromQuery] bool includeInactive = false, CancellationToken ct = default)
    {
        var query = _db.EducationalOrganizations.Include(o => o.Programs).AsQueryable();
        if (!includeInactive)
            query = query.Where(o => o.IsActive);

        var items = await query
            .OrderBy(o => o.ShortName)
            .Select(o => new OrganizationDto
            {
                Id = o.Id,
                Name = o.Name,
                ShortName = o.ShortName,
                City = o.City,
                Address = o.Address,
                IsActive = o.IsActive,
                ProgramsCount = o.Programs.Count(p => p.IsActive)
            })
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>
    /// Получение образовательной организации по идентификатору.
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(OrganizationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrganizationDto>> GetById(Guid id, CancellationToken ct)
    {
        var o = await _db.EducationalOrganizations
            .Include(x => x.Programs)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Образовательная организация не найдена.", "organization_not_found");

        return Ok(new OrganizationDto
        {
            Id = o.Id,
            Name = o.Name,
            ShortName = o.ShortName,
            City = o.City,
            Address = o.Address,
            IsActive = o.IsActive,
            ProgramsCount = o.Programs.Count(p => p.IsActive)
        });
    }

    /// <summary>
    /// Создание новой образовательной организации (только администратор).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(OrganizationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrganizationDto>> Create([FromBody] UpsertOrganizationRequestDto request, CancellationToken ct)
    {
        var entity = new EducationalOrganization
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            ShortName = request.ShortName.Trim(),
            City = request.City.Trim(),
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
            IsActive = request.IsActive
        };

        _db.EducationalOrganizations.Add(entity);
        await _db.SaveChangesAsync(ct);

        var dto = new OrganizationDto
        {
            Id = entity.Id,
            Name = entity.Name,
            ShortName = entity.ShortName,
            City = entity.City,
            Address = entity.Address,
            IsActive = entity.IsActive,
            ProgramsCount = 0
        };

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, dto);
    }

    /// <summary>
    /// Обновление данных образовательной организации (только администратор).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(OrganizationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrganizationDto>> Update(Guid id, [FromBody] UpsertOrganizationRequestDto request, CancellationToken ct)
    {
        var entity = await _db.EducationalOrganizations.Include(x => x.Programs).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Образовательная организация не найдена.", "organization_not_found");

        entity.Name = request.Name.Trim();
        entity.ShortName = request.ShortName.Trim();
        entity.City = request.City.Trim();
        entity.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);

        return Ok(new OrganizationDto
        {
            Id = entity.Id,
            Name = entity.Name,
            ShortName = entity.ShortName,
            City = entity.City,
            Address = entity.Address,
            IsActive = entity.IsActive,
            ProgramsCount = entity.Programs.Count(p => p.IsActive)
        });
    }

    /// <summary>
    /// Удаление образовательной организации (только администратор, если нет привязанных специальностей).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var entity = await _db.EducationalOrganizations.Include(x => x.Programs).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Образовательная организация не найдена.", "organization_not_found");

        if (entity.Programs.Count > 0)
            throw new ApiException(409, "Невозможно удалить организацию, к которой привязаны специальности.", "organization_in_use");

        _db.EducationalOrganizations.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
