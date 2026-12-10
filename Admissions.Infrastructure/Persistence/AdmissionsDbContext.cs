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
    public DbSet<Applicant> Applicants => Set<Applicant>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EducationalOrganization> EducationalOrganizations => Set<EducationalOrganization>();
    public DbSet<StudyProgram> Programs => Set<StudyProgram>();
    public DbSet<Domain.Entities.Application> Applications => Set<Domain.Entities.Application>();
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
