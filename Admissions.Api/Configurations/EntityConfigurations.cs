using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Admissions.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Email).IsRequired().HasMaxLength(200);
        builder.Property(x => x.PasswordHash).IsRequired().HasMaxLength(500);
        builder.Property(x => x.EmailConfirmed).HasDefaultValue(true);
        builder.Property(x => x.Role).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(x => x.Email).IsUnique();
    }
}

public class TwoFactorCodeConfiguration : IEntityTypeConfiguration<TwoFactorCode>
{
    public void Configure(EntityTypeBuilder<TwoFactorCode> builder)
    {
        builder.ToTable("TwoFactorCodes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.ChallengeToken).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(16);

        builder.HasIndex(x => x.ChallengeToken).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.CreatedAt });

        builder.HasOne(x => x.User)
            .WithMany(u => u.TwoFactorCodes)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ApplicantConfiguration : IEntityTypeConfiguration<Applicant>
{
    public void Configure(EntityTypeBuilder<Applicant> builder)
    {
        builder.ToTable("Applicants");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.LastName).HasMaxLength(100);
        builder.Property(x => x.FirstName).HasMaxLength(100);
        builder.Property(x => x.MiddleName).HasMaxLength(100);
        builder.Property(x => x.Gender).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Phone).HasMaxLength(30);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.IsStudent).HasDefaultValue(false);
        builder.Property(x => x.LivesInDormitory).HasDefaultValue(false);

        builder.HasIndex(x => x.UserId).IsUnique();
        builder.HasIndex(x => new { x.LastName, x.FirstName });
        builder.HasIndex(x => x.IsStudent);
        builder.HasIndex(x => x.LivesInDormitory);

        builder.HasOne(x => x.User)
            .WithOne(u => u.Applicant)
            .HasForeignKey<Applicant>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ApplicantDocumentsDataConfiguration : IEntityTypeConfiguration<ApplicantDocumentsData>
{
    public void Configure(EntityTypeBuilder<ApplicantDocumentsData> builder)
    {
        builder.ToTable("ApplicantDocumentsData");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Snils).HasMaxLength(20);
        builder.Property(x => x.PassportSeriesNumber).HasMaxLength(30);
        builder.Property(x => x.PassportIssuedBy).HasMaxLength(300);
        builder.Property(x => x.PreviousSchoolName).HasMaxLength(300);
        builder.Property(x => x.CertificateNumber).HasMaxLength(60);
        builder.Property(x => x.AverageCertificateScore).HasPrecision(4, 2);

        builder.HasIndex(x => x.ApplicantId).IsUnique();
        builder.HasIndex(x => x.Snils);

        builder.HasOne(x => x.Applicant)
            .WithOne(a => a.DocumentsData)
            .HasForeignKey<ApplicantDocumentsData>(x => x.ApplicantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.StudyBase)
            .WithMany(s => s.ApplicantDocuments)
            .HasForeignKey(x => x.StudyBaseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.FullName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Position).HasMaxLength(150);
        builder.Property(x => x.Department).HasMaxLength(150);
        builder.HasIndex(x => x.UserId).IsUnique();

        builder.HasOne(x => x.User)
            .WithOne(u => u.Employee)
            .HasForeignKey<Employee>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class EducationalOrganizationConfiguration : IEntityTypeConfiguration<EducationalOrganization>
{
    public void Configure(EntityTypeBuilder<EducationalOrganization> builder)
    {
        builder.ToTable("EducationalOrganizations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(300);
        builder.Property(x => x.ShortName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.City).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Address).HasMaxLength(300);
    }
}

public class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> builder)
    {
        builder.ToTable("Subjects");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(250);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(30);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

public class StudentGroupConfiguration : IEntityTypeConfiguration<StudentGroup>
{
    public void Configure(EntityTypeBuilder<StudentGroup> builder)
    {
        builder.ToTable("Groups");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(50);
        builder.Property(x => x.AdmissionYear).IsRequired();
        builder.Property(x => x.Course).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasIndex(x => x.SubjectId);

        builder.HasOne(x => x.Subject)
            .WithMany(s => s.Groups)
            .HasForeignKey(x => x.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class EducationLevelLookupConfiguration : IEntityTypeConfiguration<EducationLevelLookup>
{
    public void Configure(EntityTypeBuilder<EducationLevelLookup> builder)
    {
        builder.ToTable("EducationLevels");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(50);
        builder.HasIndex(x => x.Name).IsUnique();

        builder.HasData(new EducationLevelLookup { Id = 1, Name = "СПО" });
    }
}

public class StudyBaseConfiguration : IEntityTypeConfiguration<StudyBase>
{
    public void Configure(EntityTypeBuilder<StudyBase> builder)
    {
        builder.ToTable("StudyBases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Code).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => x.Code).IsUnique();

        builder.HasData(
            new StudyBase { Id = 1, Code = EducationBase.Grade9, Name = "На базе 9 классов" },
            new StudyBase { Id = 2, Code = EducationBase.Grade11, Name = "На базе 11 классов" });
    }
}

public class EducationFormLookupConfiguration : IEntityTypeConfiguration<EducationFormLookup>
{
    public void Configure(EntityTypeBuilder<EducationFormLookup> builder)
    {
        builder.ToTable("EducationForms");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Code).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => x.Code).IsUnique();

        builder.HasData(
            new EducationFormLookup { Id = 1, Code = EducationForm.FullTime, Name = "Очная" },
            new EducationFormLookup { Id = 2, Code = EducationForm.PartTime, Name = "Очно-заочная" },
            new EducationFormLookup { Id = 3, Code = EducationForm.Extramural, Name = "Заочная" });
    }
}

public class EducationBasisLookupConfiguration : IEntityTypeConfiguration<EducationBasisLookup>
{
    public void Configure(EntityTypeBuilder<EducationBasisLookup> builder)
    {
        builder.ToTable("EducationBases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Code).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => x.Code).IsUnique();

        builder.HasData(
            new EducationBasisLookup { Id = 1, Code = EducationBasis.Budget, Name = "Бюджет" },
            new EducationBasisLookup { Id = 2, Code = EducationBasis.Paid, Name = "Платное" });
    }
}

public class StudyProgramConfiguration : IEntityTypeConfiguration<StudyProgram>
{
    public void Configure(EntityTypeBuilder<StudyProgram> builder)
    {
        builder.ToTable("Programs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.HasIndex(x => new { x.OrganizationId, x.SubjectId, x.StudyBaseId, x.EducationFormId, x.EducationBasisId })
            .HasDatabaseName("IX_Programs_Composite");
        builder.HasIndex(x => x.IsActive);

        builder.HasOne(x => x.Organization)
            .WithMany(o => o.Programs)
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Subject)
            .WithMany(s => s.Programs)
            .HasForeignKey(x => x.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.EducationLevel)
            .WithMany(l => l.Programs)
            .HasForeignKey(x => x.EducationLevelId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.StudyBase)
            .WithMany(b => b.Programs)
            .HasForeignKey(x => x.StudyBaseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.EducationForm)
            .WithMany(f => f.Programs)
            .HasForeignKey(x => x.EducationFormId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.EducationBasis)
            .WithMany(b => b.Programs)
            .HasForeignKey(x => x.EducationBasisId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ApplicationConfiguration : IEntityTypeConfiguration<Domain.Entities.Application>
{
    public void Configure(EntityTypeBuilder<Domain.Entities.Application> builder)
    {
        builder.ToTable("Applications", t =>
        {
            t.HasCheckConstraint("CK_Applications_Priority_Positive", "`Priority` >= 1");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Comment).HasMaxLength(1000);

        builder.HasIndex(x => new { x.ApplicantId, x.ProgramId }).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAt);

        builder.HasOne(x => x.Applicant)
            .WithMany(a => a.Applications)
            .HasForeignKey(x => x.ApplicantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Program)
            .WithMany(p => p.Applications)
            .HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ApplicationEnrollmentConfiguration : IEntityTypeConfiguration<ApplicationEnrollment>
{
    public void Configure(EntityTypeBuilder<ApplicationEnrollment> builder)
    {
        builder.ToTable("ApplicationEnrollments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);

        builder.HasIndex(x => x.ApplicationId).IsUnique();
        builder.HasIndex(x => new { x.ApplicantId, x.ProgramId }).IsUnique();
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.Application)
            .WithOne(a => a.Enrollment)
            .HasForeignKey<ApplicationEnrollment>(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Applicant)
            .WithMany(a => a.Enrollments)
            .HasForeignKey(x => x.ApplicantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Program)
            .WithMany(p => p.Enrollments)
            .HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Group)
            .WithMany(g => g.Enrollments)
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("Documents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.FileName).IsRequired().HasMaxLength(255);
        builder.Property(x => x.StoredFileName).IsRequired().HasMaxLength(255);
        builder.Property(x => x.FilePath).IsRequired().HasMaxLength(500);
        builder.Property(x => x.ContentType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.VerificationStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.VerificationComment).HasMaxLength(1000);

        builder.HasIndex(x => x.ApplicationId);
        builder.HasIndex(x => x.ApplicantId);

        builder.HasOne(x => x.Applicant)
            .WithMany(a => a.Documents)
            .HasForeignKey(x => x.ApplicantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Application)
            .WithMany(a => a.Documents)
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RecognizedDataConfiguration : IEntityTypeConfiguration<RecognizedData>
{
    public void Configure(EntityTypeBuilder<RecognizedData> builder)
    {
        builder.ToTable("RecognizedData");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.ExtractedText).IsRequired();
        builder.Property(x => x.RecognizedFields).HasColumnType("longtext").IsRequired();
        builder.Property(x => x.EngineUsed).HasMaxLength(100);
        builder.HasIndex(x => x.DocumentId).IsUnique();

        builder.HasOne(x => x.Document)
            .WithOne(d => d.RecognizedData)
            .HasForeignKey<RecognizedData>(x => x.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ApplicationHistoryConfiguration : IEntityTypeConfiguration<ApplicationHistory>
{
    public void Configure(EntityTypeBuilder<ApplicationHistory> builder)
    {
        builder.ToTable("ApplicationHistory");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.OldStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.ChangedByName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Comment).HasMaxLength(1000);

        builder.HasIndex(x => new { x.ApplicationId, x.ChangedAt });

        builder.HasOne(x => x.Application)
            .WithMany(a => a.History)
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ChangedByUser)
            .WithMany()
            .HasForeignKey(x => x.ChangedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("SystemSettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.CampaignName).IsRequired().HasMaxLength(200);
    }
}

public class RoleTokenConfiguration : IEntityTypeConfiguration<RoleToken>
{
    public void Configure(EntityTypeBuilder<RoleToken> builder)
    {
        builder.ToTable("RoleTokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Token).IsRequired().HasMaxLength(128);
        builder.Property(x => x.TargetRole).HasConversion<string>().HasMaxLength(30);

        builder.HasIndex(x => x.Token).IsUnique();
        builder.HasIndex(x => new { x.ExpiresAt, x.IsUsed });

        builder.HasOne(x => x.IssuedByUser)
            .WithMany(u => u.IssuedRoleTokens)
            .HasForeignKey(x => x.IssuedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.UsedByUser)
            .WithMany()
            .HasForeignKey(x => x.UsedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class DormitoryRequestConfiguration : IEntityTypeConfiguration<DormitoryRequest>
{
    public void Configure(EntityTypeBuilder<DormitoryRequest> builder)
    {
        builder.ToTable("DormitoryRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.PreferredRoomType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Comment).HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.ReviewComment).HasMaxLength(1000);

        builder.HasIndex(x => x.ApplicantId);
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.Applicant)
            .WithMany(a => a.DormitoryRequests)
            .HasForeignKey(x => x.ApplicantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ReviewedByUser)
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class ApiTokenConfiguration : IEntityTypeConfiguration<ApiToken>
{
    public void Configure(EntityTypeBuilder<ApiToken> builder)
    {
        builder.ToTable("ApiTokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
        builder.Property(x => x.Token).IsRequired().HasMaxLength(128);
        builder.Property(x => x.Role).HasConversion<string>().HasMaxLength(30);

        builder.HasIndex(x => x.Token).IsUnique();
        builder.HasIndex(x => x.IsRevoked);

        builder.HasOne(x => x.CreatedByUser)
            .WithMany(u => u.CreatedApiTokens)
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
