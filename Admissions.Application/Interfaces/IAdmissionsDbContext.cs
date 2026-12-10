using Admissions.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Application.Interfaces;

public interface IAdmissionsDbContext
{
    DbSet<User> Users { get; }
    DbSet<Applicant> Applicants { get; }
    DbSet<Employee> Employees { get; }
    DbSet<EducationalOrganization> EducationalOrganizations { get; }
    DbSet<StudyProgram> Programs { get; }
    DbSet<Domain.Entities.Application> Applications { get; }
    DbSet<Document> Documents { get; }
    DbSet<RecognizedData> RecognizedData { get; }
    DbSet<ApplicationHistory> ApplicationHistory { get; }
    DbSet<SystemSetting> SystemSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
