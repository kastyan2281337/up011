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
    /// Получение списка образовательных программ СПО (в 3НФ: связка со справочниками Subjects, StudyBases, EducationForms, EducationBases).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProgramDto>>> GetAll(
        [FromQuery] int? organizationId,
        [FromQuery] int? subjectId,
        [FromQuery] EducationBase? baseEducation,
        [FromQuery] EducationForm? educationForm,
        [FromQuery] EducationBasis? educationBasis,
        [FromQuery] string? search,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var query = _db.Programs
            .Include(p => p.Organization)
            .Include(p => p.Subject)
            .Include(p => p.EducationLevel)
            .Include(p => p.StudyBase)
            .Include(p => p.EducationForm)
            .Include(p => p.EducationBasis)
            .AsQueryable();

        if (!includeInactive)
            query = query.Where(p => p.IsActive && p.Organization.IsActive);

        if (organizationId.HasValue)
            query = query.Where(p => p.OrganizationId == organizationId.Value);

        if (subjectId.HasValue)
            query = query.Where(p => p.SubjectId == subjectId.Value);

        if (baseEducation.HasValue)
            query = query.Where(p => p.StudyBase.Code == baseEducation.Value);

        if (educationForm.HasValue)
            query = query.Where(p => p.EducationForm.Code == educationForm.Value);

        if (educationBasis.HasValue)
            query = query.Where(p => p.EducationBasis.Code == educationBasis.Value);

        var programs = await query
            .OrderBy(p => p.Subject.Code)
            .ThenBy(p => p.StudyBase.Code)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            programs = programs.Where(p =>
                p.Subject.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Subject.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Organization.ShortName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Organization.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return Ok(programs.Select(DomainMappers.ToProgramDto).ToList());
    }

    /// <summary>
    /// Получение детальной информации о программе по идентификатору.
    /// </summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProgramDto>> GetById(int id, CancellationToken ct)
    {
        var p = await _db.Programs
            .Include(x => x.Organization)
            .Include(x => x.Subject)
            .Include(x => x.EducationLevel)
            .Include(x => x.StudyBase)
            .Include(x => x.EducationForm)
            .Include(x => x.EducationBasis)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Программа обучения не найдена.", "program_not_found");

        return Ok(DomainMappers.ToProgramDto(p));
    }

    /// <summary>
    /// Создание новой программы СПО в 3НФ (только администратор).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProgramDto>> Create([FromBody] UpsertProgramRequestDto request, CancellationToken ct)
    {
        var org = await _db.EducationalOrganizations.FirstOrDefaultAsync(o => o.Id == request.OrganizationId, ct)
            ?? throw new ApiException(404, "Выбранная организация не найдена.", "organization_not_found");

        var subject = await ResolveOrCreateSubjectAsync(request, ct);
        var level = await ResolveOrCreateLevelAsync(request.EducationLevel, ct);
        var studyBase = await _db.StudyBases.FirstAsync(b => b.Code == request.BaseEducation, ct);
        var eduForm = await _db.EducationForms.FirstAsync(f => f.Code == request.EducationForm, ct);
        var eduBasis = await _db.EducationBases.FirstAsync(b => b.Code == request.EducationBasis, ct);

        var entity = new StudyProgram
        {
            OrganizationId = org.Id,
            SubjectId = subject.Id,
            EducationLevelId = level.Id,
            StudyBaseId = studyBase.Id,
            EducationFormId = eduForm.Id,
            EducationBasisId = eduBasis.Id,
            DurationMonths = request.DurationMonths,
            BudgetSeats = request.BudgetSeats,
            PaidSeats = request.PaidSeats,
            RequiresMedicalCertificate = request.RequiresMedicalCertificate,
            RequiresEntranceTest = request.RequiresEntranceTest,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = request.IsActive,
            Organization = org,
            Subject = subject,
            EducationLevel = level,
            StudyBase = studyBase,
            EducationForm = eduForm,
            EducationBasis = eduBasis
        };

        _db.Programs.Add(entity);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, DomainMappers.ToProgramDto(entity));
    }

    /// <summary>
    /// Обновление параметров программы СПО (только администратор).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProgramDto>> Update(int id, [FromBody] UpsertProgramRequestDto request, CancellationToken ct)
    {
        var entity = await _db.Programs
            .Include(x => x.Organization)
            .Include(x => x.Subject)
            .Include(x => x.EducationLevel)
            .Include(x => x.StudyBase)
            .Include(x => x.EducationForm)
            .Include(x => x.EducationBasis)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Программа обучения не найдена.", "program_not_found");

        var org = await _db.EducationalOrganizations.FirstOrDefaultAsync(o => o.Id == request.OrganizationId, ct)
            ?? throw new ApiException(404, "Выбранная организация не найдена.", "organization_not_found");

        var subject = await ResolveOrCreateSubjectAsync(request, ct);
        var level = await ResolveOrCreateLevelAsync(request.EducationLevel, ct);
        var studyBase = await _db.StudyBases.FirstAsync(b => b.Code == request.BaseEducation, ct);
        var eduForm = await _db.EducationForms.FirstAsync(f => f.Code == request.EducationForm, ct);
        var eduBasis = await _db.EducationBases.FirstAsync(b => b.Code == request.EducationBasis, ct);

        entity.OrganizationId = org.Id;
        entity.Organization = org;
        entity.SubjectId = subject.Id;
        entity.Subject = subject;
        entity.EducationLevelId = level.Id;
        entity.EducationLevel = level;
        entity.StudyBaseId = studyBase.Id;
        entity.StudyBase = studyBase;
        entity.EducationFormId = eduForm.Id;
        entity.EducationForm = eduForm;
        entity.EducationBasisId = eduBasis.Id;
        entity.EducationBasis = eduBasis;
        entity.DurationMonths = request.DurationMonths;
        entity.BudgetSeats = request.BudgetSeats;
        entity.PaidSeats = request.PaidSeats;
        entity.RequiresMedicalCertificate = request.RequiresMedicalCertificate;
        entity.RequiresEntranceTest = request.RequiresEntranceTest;
        entity.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);
        return Ok(DomainMappers.ToProgramDto(entity));
    }

    /// <summary>
    /// Удаление программы СПО (только администратор, если по ней нет заявлений).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await _db.Programs.Include(p => p.Applications).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new ApiException(404, "Программа обучения не найдена.", "program_not_found");

        if (entity.Applications.Count > 0)
            throw new ApiException(409, "Невозможно удалить программу, по которой уже поданы заявления.", "program_in_use");

        _db.Programs.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<Subject> ResolveOrCreateSubjectAsync(UpsertProgramRequestDto request, CancellationToken ct)
    {
        if (request.SubjectId.HasValue && request.SubjectId.Value > 0)
        {
            return await _db.Subjects.FirstOrDefaultAsync(s => s.Id == request.SubjectId.Value, ct)
                ?? throw new ApiException(404, "Выбранная специальность (Subject) не найдена.", "subject_not_found");
        }

        var code = request.Code.Trim();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            throw new ApiException(400, "Укажите SubjectId либо код и наименование специальности.", "subject_required");

        var existing = await _db.Subjects.FirstOrDefaultAsync(s => s.Code == code, ct);
        if (existing != null)
        {
            if (!string.Equals(existing.Name, name, StringComparison.Ordinal))
                existing.Name = name;
            return existing;
        }

        var created = new Subject { Code = code, Name = name };
        _db.Subjects.Add(created);
        await _db.SaveChangesAsync(ct);
        return created;
    }

    private async Task<EducationLevelLookup> ResolveOrCreateLevelAsync(string? rawLevel, CancellationToken ct)
    {
        var levelName = string.IsNullOrWhiteSpace(rawLevel) ? "СПО" : rawLevel.Trim();
        var existing = await _db.EducationLevels.FirstOrDefaultAsync(l => l.Name == levelName, ct);
        if (existing != null) return existing;

        var created = new EducationLevelLookup { Name = levelName };
        _db.EducationLevels.Add(created);
        await _db.SaveChangesAsync(ct);
        return created;
    }
}
