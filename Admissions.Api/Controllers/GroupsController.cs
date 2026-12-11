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
public class GroupsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public GroupsController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение списка учебных групп (таблица Groups: название/код, специальность Subject, год, курс, число зачисленных студентов).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<GroupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GroupDto>>> GetAll([FromQuery] int? subjectId, CancellationToken ct)
    {
        var query = _db.Groups
            .Include(g => g.Subject)
            .Include(g => g.Enrollments)
            .AsQueryable();

        if (subjectId.HasValue)
            query = query.Where(g => g.SubjectId == subjectId.Value);

        var items = await query
            .OrderBy(g => g.Subject.Code)
            .ThenBy(g => g.Course)
            .ThenBy(g => g.Name)
            .Select(g => new GroupDto
            {
                Id = g.Id,
                Name = g.Name,
                SubjectId = g.SubjectId,
                SubjectName = g.Subject.Name,
                SubjectCode = g.Subject.Code,
                AdmissionYear = g.AdmissionYear,
                Course = g.Course,
                StudentsCount = g.Enrollments.Count
            })
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>
    /// Создание новой учебной группы (сотрудник приёмной комиссии или администратор).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(GroupDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupDto>> Create([FromBody] UpsertGroupRequestDto request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await _db.Groups.AnyAsync(g => g.Name == name, ct))
            throw new ApiException(409, "Группа с таким названием уже существует.", "group_name_exists");

        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.Id == request.SubjectId, ct)
            ?? throw new ApiException(404, "Специальность не найдена.", "subject_not_found");

        var entity = new StudentGroup
        {
            Name = name,
            SubjectId = subject.Id,
            AdmissionYear = request.AdmissionYear,
            Course = request.Course
        };

        _db.Groups.Add(entity);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetAll), new GroupDto
        {
            Id = entity.Id,
            Name = entity.Name,
            SubjectId = entity.SubjectId,
            SubjectName = subject.Name,
            SubjectCode = subject.Code,
            AdmissionYear = entity.AdmissionYear,
            Course = entity.Course,
            StudentsCount = 0
        });
    }

    /// <summary>
    /// Обновление параметров учебной группы.
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Officer,Admin")]
    [ProducesResponseType(typeof(GroupDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GroupDto>> Update(int id, [FromBody] UpsertGroupRequestDto request, CancellationToken ct)
    {
        var entity = await _db.Groups
            .Include(g => g.Enrollments)
            .FirstOrDefaultAsync(g => g.Id == id, ct)
            ?? throw new ApiException(404, "Группа не найдена.", "group_not_found");

        var name = request.Name.Trim();
        if (await _db.Groups.AnyAsync(g => g.Name == name && g.Id != id, ct))
            throw new ApiException(409, "Группа с таким названием уже существует.", "group_name_exists");

        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.Id == request.SubjectId, ct)
            ?? throw new ApiException(404, "Специальность не найдена.", "subject_not_found");

        entity.Name = name;
        entity.SubjectId = subject.Id;
        entity.AdmissionYear = request.AdmissionYear;
        entity.Course = request.Course;
        await _db.SaveChangesAsync(ct);

        return Ok(new GroupDto
        {
            Id = entity.Id,
            Name = entity.Name,
            SubjectId = entity.SubjectId,
            SubjectName = subject.Name,
            SubjectCode = subject.Code,
            AdmissionYear = entity.AdmissionYear,
            Course = entity.Course,
            StudentsCount = entity.Enrollments.Count
        });
    }

    /// <summary>
    /// Удаление учебной группы (если в ней нет зачисленных студентов).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await _db.Groups
            .Include(g => g.Enrollments)
            .FirstOrDefaultAsync(g => g.Id == id, ct)
            ?? throw new ApiException(404, "Группа не найдена.", "group_not_found");

        if (entity.Enrollments.Count > 0)
            throw new ApiException(409, "Нельзя удалить группу, в которую уже зачислены студенты.", "group_in_use");

        _db.Groups.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
