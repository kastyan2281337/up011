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
public class SubjectsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public SubjectsController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение справочника специальностей (таблица Subjects для 3НФ в Programs и привязки групп).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<SubjectDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SubjectDto>>> GetAll(CancellationToken ct)
    {
        var items = await _db.Subjects
            .Include(s => s.Programs)
            .Include(s => s.Groups)
            .OrderBy(s => s.Code)
            .Select(s => new SubjectDto
            {
                Id = s.Id,
                Code = s.Code,
                Name = s.Name,
                ProgramsCount = s.Programs.Count,
                GroupsCount = s.Groups.Count
            })
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>
    /// Добавление специальности в справочник Subjects (только администратор).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(SubjectDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubjectDto>> Create([FromBody] UpsertSubjectRequestDto request, CancellationToken ct)
    {
        var code = request.Code.Trim();
        var name = request.Name.Trim();
        if (await _db.Subjects.AnyAsync(s => s.Code == code, ct))
            throw new ApiException(409, "Специальность с таким кодом уже существует.", "subject_code_exists");

        var entity = new Subject { Code = code, Name = name };
        _db.Subjects.Add(entity);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetAll), new SubjectDto
        {
            Id = entity.Id,
            Code = entity.Code,
            Name = entity.Name,
            ProgramsCount = 0,
            GroupsCount = 0
        });
    }

    /// <summary>
    /// Обновление специальности (только администратор).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(SubjectDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SubjectDto>> Update(int id, [FromBody] UpsertSubjectRequestDto request, CancellationToken ct)
    {
        var entity = await _db.Subjects
            .Include(s => s.Programs)
            .Include(s => s.Groups)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(404, "Специальность не найдена.", "subject_not_found");

        var code = request.Code.Trim();
        if (await _db.Subjects.AnyAsync(s => s.Code == code && s.Id != id, ct))
            throw new ApiException(409, "Специальность с таким кодом уже существует.", "subject_code_exists");

        entity.Code = code;
        entity.Name = request.Name.Trim();
        await _db.SaveChangesAsync(ct);

        return Ok(new SubjectDto
        {
            Id = entity.Id,
            Code = entity.Code,
            Name = entity.Name,
            ProgramsCount = entity.Programs.Count,
            GroupsCount = entity.Groups.Count
        });
    }

    /// <summary>
    /// Удаление специальности (если нет привязанных программ и групп).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await _db.Subjects
            .Include(s => s.Programs)
            .Include(s => s.Groups)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new ApiException(404, "Специальность не найдена.", "subject_not_found");

        if (entity.Programs.Count > 0 || entity.Groups.Count > 0)
            throw new ApiException(409, "Нельзя удалить специальность, к которой привязаны программы или группы.", "subject_in_use");

        _db.Subjects.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
