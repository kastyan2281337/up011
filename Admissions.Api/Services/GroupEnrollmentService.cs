using Admissions.Application.Common;
using Admissions.Application.DTOs.Students;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Services;

/// <summary>
/// Сервис прямого зачисления / перевода студента или абитуриента в учебную группу.
/// </summary>
public class GroupEnrollmentService
{
    private readonly IAdmissionsDbContext _db;

    public GroupEnrollmentService(IAdmissionsDbContext db)
    {
        _db = db;
    }

    public async Task<StudentListItemDto> EnrollApplicantToGroupAsync(
        int applicantId,
        int groupId,
        int actorUserId,
        string actorName,
        string? comment,
        CancellationToken ct)
    {
        var group = await _db.Groups
            .Include(g => g.Subject)
            .FirstOrDefaultAsync(g => g.Id == groupId, ct)
            ?? throw new ApiException(404, "Учебная группа не найдена.", "group_not_found");

        var applicant = await _db.Applicants
            .Include(a => a.User)
            .Include(a => a.Applications).ThenInclude(app => app.Program)
            .Include(a => a.Enrollments).ThenInclude(e => e.Group)
            .FirstOrDefaultAsync(a => a.Id == applicantId, ct)
            ?? throw new ApiException(404, "Абитуриент / студент не найден.", "student_not_found");

        var targetApp = applicant.Applications
            .Where(a => a.Program.SubjectId == group.SubjectId)
            .OrderByDescending(a => a.Status == ApplicationStatus.Enrolled)
            .ThenBy(a => a.Priority)
            .FirstOrDefault()
            ?? applicant.Applications
                .OrderByDescending(a => a.Status == ApplicationStatus.Enrolled)
                .ThenBy(a => a.Priority)
                .FirstOrDefault();

        if (targetApp == null)
        {
            var program = await _db.Programs.FirstOrDefaultAsync(p => p.SubjectId == group.SubjectId && p.IsActive, ct)
                ?? await _db.Programs.FirstOrDefaultAsync(p => p.SubjectId == group.SubjectId, ct)
                ?? await _db.Programs.FirstOrDefaultAsync(ct)
                ?? throw new ApiException(400, "В системе не найдено ни одной образовательной программы для зачисления.", "program_not_found");

            targetApp = new Domain.Entities.Application
            {
                ApplicantId = applicant.Id,
                ProgramId = program.Id,
                Priority = 1,
                OriginalSubmitted = true,
                Status = ApplicationStatus.Enrolled,
                SubmittedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                Comment = string.IsNullOrWhiteSpace(comment) ? $"Зачислен в группу {group.Name}" : comment.Trim()
            };
            _db.Applications.Add(targetApp);
            await _db.SaveChangesAsync(ct);
        }
        else
        {
            var oldStatus = targetApp.Status;
            targetApp.Status = ApplicationStatus.Enrolled;
            targetApp.UpdatedAt = DateTime.UtcNow;

            if (oldStatus != ApplicationStatus.Enrolled)
            {
                _db.ApplicationHistory.Add(new ApplicationHistory
                {
                    ApplicationId = targetApp.Id,
                    OldStatus = oldStatus,
                    NewStatus = ApplicationStatus.Enrolled,
                    ChangedBy = actorUserId,
                    ChangedByName = actorName,
                    Comment = string.IsNullOrWhiteSpace(comment) ? $"Зачислен в группу {group.Name}" : comment.Trim(),
                    ChangedAt = DateTime.UtcNow
                });
            }
        }

        var enrollment = await _db.ApplicationEnrollments
            .FirstOrDefaultAsync(e => e.ApplicationId == targetApp.Id, ct);

        if (enrollment == null)
        {
            enrollment = new ApplicationEnrollment
            {
                ApplicationId = targetApp.Id,
                ApplicantId = applicant.Id,
                ProgramId = targetApp.ProgramId,
                Status = EnrollmentStatus.Enrolled,
                GroupId = group.Id,
                UpdatedAt = DateTime.UtcNow
            };
            _db.ApplicationEnrollments.Add(enrollment);
        }
        else
        {
            enrollment.Status = EnrollmentStatus.Enrolled;
            enrollment.GroupId = group.Id;
            enrollment.UpdatedAt = DateTime.UtcNow;
        }

        applicant.IsStudent = true;
        applicant.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return new StudentListItemDto
        {
            Id = applicant.Id,
            UserId = applicant.UserId,
            FullName = DomainMappers.FormatFullName(applicant.LastName, applicant.FirstName, applicant.MiddleName, applicant.User.Email),
            Email = applicant.User.Email,
            Phone = applicant.Phone,
            IsStudent = applicant.IsStudent,
            LivesInDormitory = applicant.LivesInDormitory,
            GroupId = group.Id,
            GroupName = group.Name
        };
    }
}
