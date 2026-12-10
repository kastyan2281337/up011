using Admissions.Domain.Entities;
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
        builder.Property(x => x.Password).IsRequired().HasMaxLength(255);
        builder.Property(x => x.Role).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(x => x.Email).IsUnique();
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
        builder.Property(x => x.Snils).HasMaxLength(20);
        builder.Property(x => x.PassportSeriesNumber).HasMaxLength(30);
        builder.Property(x => x.PassportIssuedBy).HasMaxLength(300);
        builder.Property(x => x.EducationBase).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.PreviousSchoolName).HasMaxLength(300);
        builder.Property(x => x.CertificateNumber).HasMaxLength(60);
        builder.Property(x => x.AverageCertificateScore).HasPrecision(4, 2);

        builder.HasIndex(x => x.UserId).IsUnique();
        builder.HasIndex(x => x.Snils);
        builder.HasIndex(x => new { x.LastName, x.FirstName });

        builder.HasOne(x => x.User)
            .WithOne(u => u.Applicant)
            .HasForeignKey<Applicant>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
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

public class StudyProgramConfiguration : IEntityTypeConfiguration<StudyProgram>
{
    public void Configure(EntityTypeBuilder<StudyProgram> builder)
    {
        builder.ToTable("Programs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(250);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(30);
        builder.Property(x => x.EducationLevel).IsRequired().HasMaxLength(50);
        builder.Property(x => x.BaseEducation).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.EducationForm).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.EducationBasis).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.HasIndex(x => new { x.OrganizationId, x.Code, x.BaseEducation, x.EducationForm, x.EducationBasis });
        builder.HasIndex(x => x.IsActive);

        builder.HasOne(x => x.Organization)
            .WithMany(o => o.Programs)
            .HasForeignKey(x => x.OrganizationId)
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
