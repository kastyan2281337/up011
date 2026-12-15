using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Infrastructure.Persistence;

public class AdmissionsDbContext : DbContext, IAdmissionsDbContext
{
    public AdmissionsDbContext(DbContextOptions<AdmissionsDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<TwoFactorCode> TwoFactorCodes => Set<TwoFactorCode>();
    public DbSet<RoleToken> RoleTokens => Set<RoleToken>();
    public DbSet<ApiToken> ApiTokens => Set<ApiToken>();
    public DbSet<Applicant> Applicants => Set<Applicant>();
    public DbSet<ApplicantDocumentsData> ApplicantDocumentsData => Set<ApplicantDocumentsData>();
    public DbSet<DormitoryRequest> DormitoryRequests => Set<DormitoryRequest>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EducationalOrganization> EducationalOrganizations => Set<EducationalOrganization>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<StudentGroup> Groups => Set<StudentGroup>();
    public DbSet<EducationLevelLookup> EducationLevels => Set<EducationLevelLookup>();
    public DbSet<StudyBase> StudyBases => Set<StudyBase>();
    public DbSet<EducationFormLookup> EducationForms => Set<EducationFormLookup>();
    public DbSet<EducationBasisLookup> EducationBases => Set<EducationBasisLookup>();
    public DbSet<StudyProgram> Programs => Set<StudyProgram>();
    public DbSet<Domain.Entities.Application> Applications => Set<Domain.Entities.Application>();
    public DbSet<ApplicationEnrollment> ApplicationEnrollments => Set<ApplicationEnrollment>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<RecognizedData> RecognizedData => Set<RecognizedData>();
    public DbSet<ApplicationHistory> ApplicationHistory => Set<ApplicationHistory>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AdmissionsDbContext).Assembly);
    }
}
