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
    /// Получение личного профиля и анкетных данных текущего абитуриента.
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
    /// Обновление персональной анкеты и данных СПО текущего абитуриента.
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
                "Редактирование анкеты заблокировано, пока заявление находится на проверке или принято. При необходимости сотрудник приёмной комиссии может перевести заявление в статус «Требуются исправления».",
                "profile_locked");
        }

        applicant.LastName = request.LastName.Trim();
        applicant.FirstName = request.FirstName.Trim();
        applicant.MiddleName = string.IsNullOrWhiteSpace(request.MiddleName) ? null : request.MiddleName.Trim();
        applicant.BirthDate = request.BirthDate;
        applicant.Gender = request.Gender;
        applicant.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        applicant.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        applicant.Snils = string.IsNullOrWhiteSpace(request.Snils) ? null : request.Snils.Trim();
        applicant.PassportSeriesNumber = string.IsNullOrWhiteSpace(request.PassportSeriesNumber) ? null : request.PassportSeriesNumber.Trim();
        applicant.PassportIssuedBy = string.IsNullOrWhiteSpace(request.PassportIssuedBy) ? null : request.PassportIssuedBy.Trim();
        applicant.PassportIssueDate = request.PassportIssueDate;
        applicant.EducationBase = request.EducationBase;
        applicant.PreviousSchoolName = string.IsNullOrWhiteSpace(request.PreviousSchoolName) ? null : request.PreviousSchoolName.Trim();
        applicant.CertificateNumber = string.IsNullOrWhiteSpace(request.CertificateNumber) ? null : request.CertificateNumber.Trim();
        applicant.CertificateIssueDate = request.CertificateIssueDate;
        applicant.AverageCertificateScore = request.AverageCertificateScore;
        applicant.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Ok(DomainMappers.ToProfileDto(applicant, applicant.User.Email, IsProfileEditable(applicant)));
    }

    /// <summary>
    /// Получение сводной информации для панели управления абитуриента.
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

        var settings = await _db.SystemSettings.FirstOrDefaultAsync(ct);

        return Ok(new ApplicantDashboardDto
        {
            GreetingName = DomainMappers.FormatFullName(applicant.LastName, applicant.FirstName, applicant.MiddleName, applicant.User.Email),
            ProfileCompletenessPercent = DomainMappers.CalculateProfileCompleteness(applicant),
            HasSnils = !string.IsNullOrWhiteSpace(applicant.Snils),
            AverageCertificateScore = applicant.AverageCertificateScore,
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
