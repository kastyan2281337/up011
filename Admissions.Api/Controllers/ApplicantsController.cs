using Admissions.Api.Extensions;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Applicants;
using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Applicant")]
[Produces("application/json")]
public class ApplicantsController : ControllerBase
{
    private readonly IAdmissionsDbContext _db;

    public ApplicantsController(IAdmissionsDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Получение личного профиля, статуса студента и вынесенных данных документов/образования текущего абитуриента.
    /// </summary>
    [HttpGet("profile")]
    [ProducesResponseType(typeof(ApplicantProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApplicantProfileDto>> GetProfile(CancellationToken ct)
    {
        var applicant = await GetCurrentApplicantAsync(ct);
        var isEditable = IsProfileEditable(applicant);
        return Ok(DomainMappers.ToProfileDto(applicant, applicant.User.Email, isEditable));
    }

    /// <summary>
    /// Обновление персональной анкеты и таблицы документов/образования (9/11 кл.) текущего абитуриента.
    /// </summary>
    [HttpPut("profile")]
    [ProducesResponseType(typeof(ApplicantProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApplicantProfileDto>> UpdateProfile(
        [FromBody] UpdateApplicantProfileRequestDto request,
        CancellationToken ct)
    {
        var applicant = await GetCurrentApplicantAsync(ct);
        if (!IsProfileEditable(applicant))
        {
            throw new ApiException(
                409,
                "Редактирование анкеты заблокировано, пока заявление находится на проверке, принято или зачислено.",
                "profile_locked");
        }

        applicant.LastName = request.LastName.Trim();
        applicant.FirstName = request.FirstName.Trim();
        applicant.MiddleName = string.IsNullOrWhiteSpace(request.MiddleName) ? null : request.MiddleName.Trim();
        applicant.BirthDate = request.BirthDate;
        applicant.Gender = request.Gender;
        applicant.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        applicant.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        applicant.UpdatedAt = DateTime.UtcNow;

        if (applicant.DocumentsData == null)
        {
            applicant.DocumentsData = new ApplicantDocumentsData { ApplicantId = applicant.Id };
            _db.ApplicantDocumentsData.Add(applicant.DocumentsData);
        }

        var d = applicant.DocumentsData;
        d.Snils = string.IsNullOrWhiteSpace(request.Snils) ? null : request.Snils.Trim();
        d.PassportSeriesNumber = string.IsNullOrWhiteSpace(request.PassportSeriesNumber) ? null : request.PassportSeriesNumber.Trim();
        d.PassportIssuedBy = string.IsNullOrWhiteSpace(request.PassportIssuedBy) ? null : request.PassportIssuedBy.Trim();
        d.PassportIssueDate = request.PassportIssueDate;
        d.PreviousSchoolName = string.IsNullOrWhiteSpace(request.PreviousSchoolName) ? null : request.PreviousSchoolName.Trim();
        d.CertificateNumber = string.IsNullOrWhiteSpace(request.CertificateNumber) ? null : request.CertificateNumber.Trim();
        d.CertificateIssueDate = request.CertificateIssueDate;
        d.AverageCertificateScore = request.AverageCertificateScore;
        d.UpdatedAt = DateTime.UtcNow;

        if (request.EducationBase.HasValue)
        {
            var studyBase = await _db.StudyBases.FirstOrDefaultAsync(b => b.Code == request.EducationBase.Value, ct);
            d.StudyBaseId = studyBase?.Id ?? (request.EducationBase.Value == EducationBase.Grade11 ? 2 : 1);
            d.StudyBase = studyBase;
        }
        else
        {
            d.StudyBaseId = null;
            d.StudyBase = null;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(DomainMappers.ToProfileDto(applicant, applicant.User.Email, IsProfileEditable(applicant)));
    }

    /// <summary>
    /// Получение сводной информации для панели управления абитуриента (включая статус студента и группу).
    /// </summary>
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(ApplicantDashboardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApplicantDashboardDto>> GetDashboard(CancellationToken ct)
    {
        var applicant = await GetCurrentApplicantAsync(ct);
        var docs = await _db.Documents
            .Include(d => d.RecognizedData)
            .Where(d => d.ApplicantId == applicant.Id)
            .ToListAsync(ct);

        var enrolledGroupName = await _db.ApplicationEnrollments
            .Include(e => e.Group)
            .Where(e => e.ApplicantId == applicant.Id && e.Status == EnrollmentStatus.Enrolled && e.Group != null)
            .OrderByDescending(e => e.UpdatedAt)
            .Select(e => e.Group!.Name)
            .FirstOrDefaultAsync(ct);

        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);

        return Ok(new ApplicantDashboardDto
        {
            GreetingName = DomainMappers.FormatFullName(applicant.LastName, applicant.FirstName, applicant.MiddleName, applicant.User.Email),
            IsStudent = applicant.IsStudent,
            LivesInDormitory = applicant.LivesInDormitory,
            EnrolledGroupName = enrolledGroupName,
            ProfileCompletenessPercent = DomainMappers.CalculateProfileCompleteness(applicant),
            HasSnils = !string.IsNullOrWhiteSpace(applicant.DocumentsData?.Snils),
            AverageCertificateScore = applicant.DocumentsData?.AverageCertificateScore,
            TotalApplications = applicant.Applications.Count,
            SubmittedApplications = applicant.Applications.Count(a => a.Status != ApplicationStatus.Draft),
            TotalDocuments = docs.Count,
            VerifiedDocuments = docs.Count(d => d.VerificationStatus == DocumentVerificationStatus.Verified),
            PendingOcrConfirmations = docs.Count(d => d.RecognizedData != null && !d.RecognizedData.IsConfirmed),
            CampaignName = settings?.CampaignName ?? "Приёмная кампания СПО 2026",
            IsAdmissionOpen = settings?.IsAdmissionOpen ?? true,
            ReceptionDeadline = settings?.ReceptionDeadline
        });
    }

    private async Task<Applicant> GetCurrentApplicantAsync(CancellationToken ct)
    {
        var userId = User.GetUserId();
        return await _db.Applicants
            .Include(a => a.User)
            .Include(a => a.DocumentsData).ThenInclude(d => d!.StudyBase)
            .Include(a => a.Applications)
            .FirstOrDefaultAsync(a => a.UserId == userId, ct)
            ?? throw new ApiException(404, "Профиль абитуриента не найден.", "applicant_not_found");
    }

    private static bool IsProfileEditable(Applicant applicant)
    {
        if (applicant.Applications.Count == 0) return true;
        return applicant.Applications.Any(a => a.Status is ApplicationStatus.Draft or ApplicationStatus.NeedsCorrection);
    }
}
