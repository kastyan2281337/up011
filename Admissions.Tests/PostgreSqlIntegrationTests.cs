using System.Text.Json;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Ocr;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Admissions.Infrastructure.Persistence;
using Admissions.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Tests;

[TestClass]
public class PostgreSqlIntegrationTests
{
    private static AdmissionsDbContext CreateDbContext()
    {
        var conn = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                   ?? "Host=localhost;Port=5432;Database=admissions_db;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<AdmissionsDbContext>()
            .UseNpgsql(conn, b => b.MigrationsAssembly(typeof(AdmissionsDbContext).Assembly.FullName))
            .Options;

        return new AdmissionsDbContext(options);
    }

    [TestMethod]
    public async Task SeedAndFullEntityGraph_PersistsAndQueriesInPostgreSql()
    {
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
        await DbSeeder.SeedAsync(db, new BcryptPasswordHasher());

        var program = await db.Programs.Include(p => p.Organization).FirstAsync();
        var admin = await db.Users.FirstAsync(u => u.Role == UserRole.Admin);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            Email = $"itest_{Guid.NewGuid():N}@applicant.local",
            PasswordHash = new BcryptPasswordHasher().Hash("TestPass123!"),
            Role = UserRole.Applicant
        };
        var testApplicant = new Applicant
        {
            Id = Guid.NewGuid(),
            UserId = testUser.Id,
            LastName = "Интеграционный",
            FirstName = "Тест",
            Snils = "999-888-777 66",
            EducationBase = EducationBase.Grade9,
            AverageCertificateScore = 4.90m
        };
        var testApp = new Domain.Entities.Application
        {
            Id = Guid.NewGuid(),
            ApplicantId = testApplicant.Id,
            ProgramId = program.Id,
            Priority = 1,
            OriginalSubmitted = true,
            Status = ApplicationStatus.Submitted,
            SubmittedAt = DateTime.UtcNow
        };
        var testDoc = new Document
        {
            Id = Guid.NewGuid(),
            ApplicantId = testApplicant.Id,
            ApplicationId = testApp.Id,
            DocumentType = DocumentType.Certificate,
            FileName = "attestat.pdf",
            StoredFileName = "test.pdf",
            FilePath = "2026/12/test.pdf",
            ContentType = "application/pdf",
            FileSizeBytes = 1024
        };
        var testOcr = new RecognizedData
        {
            Id = Guid.NewGuid(),
            DocumentId = testDoc.Id,
            ExtractedText = "АТТЕСТАТ 06600011122233",
            RecognizedFields = JsonSerializer.Serialize(new RecognizedFieldsDto
            {
                DocumentNumber = "06600011122233",
                CalculatedAverageScore = 4.90m
            }, DomainMappers.JsonOptions),
            Confidence = 0.96,
            EngineUsed = "PdfTextExtractor",
            IsConfirmed = true,
            ConfirmedAt = DateTime.UtcNow
        };
        var testHistory = new ApplicationHistory
        {
            Id = Guid.NewGuid(),
            ApplicationId = testApp.Id,
            OldStatus = ApplicationStatus.Submitted,
            NewStatus = ApplicationStatus.Accepted,
            ChangedBy = admin.Id,
            ChangedByName = "Тестовый администратор",
            Comment = "Интеграционная проверка БД"
        };

        try
        {
            db.Users.Add(testUser);
            db.Applicants.Add(testApplicant);
            db.Applications.Add(testApp);
            db.Documents.Add(testDoc);
            db.RecognizedData.Add(testOcr);
            db.ApplicationHistory.Add(testHistory);
            await db.SaveChangesAsync();

            // Re-read in a fresh query verifying foreign key joins and JSONB persistence
            var loaded = await db.Applications
                .AsNoTracking()
                .Include(a => a.Applicant)
                .Include(a => a.Program).ThenInclude(p => p.Organization)
                .Include(a => a.Documents).ThenInclude(d => d.RecognizedData)
                .Include(a => a.History)
                .FirstOrDefaultAsync(a => a.Id == testApp.Id);

            Assert.IsNotNull(loaded);
            Assert.AreEqual("Интеграционный", loaded.Applicant.LastName);
            Assert.AreEqual(4.90m, loaded.Applicant.AverageCertificateScore);
            Assert.AreEqual(1, loaded.Documents.Count);
            Assert.IsNotNull(loaded.Documents.First().RecognizedData);
            Assert.IsTrue(loaded.Documents.First().RecognizedData!.IsConfirmed);
            Assert.AreEqual(1, loaded.History.Count);
        }
        finally
        {
            // Clean up test data
            var hist = await db.ApplicationHistory.Where(h => h.ApplicationId == testApp.Id).ToListAsync();
            db.ApplicationHistory.RemoveRange(hist);
            var u = await db.Users.FirstOrDefaultAsync(x => x.Id == testUser.Id);
            if (u != null) db.Users.Remove(u);
            await db.SaveChangesAsync();
        }
    }
}
