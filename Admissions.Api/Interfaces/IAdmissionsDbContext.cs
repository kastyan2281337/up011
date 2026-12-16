using Admissions.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Application.Interfaces;

public interface IAdmissionsDbContext
{
    DbSet<User> Users { get; }
    DbSet<TwoFactorCode> TwoFactorCodes { get; }
    DbSet<RoleToken> RoleTokens { get; }
    DbSet<ApiToken> ApiTokens { get; }
    DbSet<Applicant> Applicants { get; }
    DbSet<ApplicantDocumentsData> ApplicantDocumentsData { get; }
    DbSet<DormitoryRequest> DormitoryRequests { get; }
    DbSet<Employee> Employees { get; }
    DbSet<EducationalOrganization> EducationalOrganizations { get; }
    DbSet<Subject> Subjects { get; }
    DbSet<StudentGroup> Groups { get; }
    DbSet<EducationLevelLookup> EducationLevels { get; }
    DbSet<StudyBase> StudyBases { get; }
    DbSet<EducationFormLookup> EducationForms { get; }
    DbSet<EducationBasisLookup> EducationBases { get; }
    DbSet<StudyProgram> Programs { get; }
    DbSet<Domain.Entities.Application> Applications { get; }
    DbSet<ApplicationEnrollment> ApplicationEnrollments { get; }
    DbSet<Document> Documents { get; }
    DbSet<RecognizedData> RecognizedData { get; }
    DbSet<ApplicationHistory> ApplicationHistory { get; }
    DbSet<SystemSetting> SystemSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
