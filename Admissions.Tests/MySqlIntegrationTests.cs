using System.Text.Json;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Ocr;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Admissions.Infrastructure;
using Admissions.Infrastructure.Persistence;
using Admissions.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Admissions.Tests;

[TestClass]
public class MySqlIntegrationTests
{
    private static string GetConnectionString() =>
        Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
        ?? "Server=127.0.0.1;Port=3306;Database=admissions_db;User=root;Password=;CharSet=utf8mb4;";

    private static AdmissionsDbContext CreateDbContext()
    {
        var conn = GetConnectionString();
        var serverVersion = DependencyInjection.ResolveServerVersion(conn);

        var options = new DbContextOptionsBuilder<AdmissionsDbContext>()
            .UseMySql(conn, serverVersion, b => b.MigrationsAssembly(typeof(AdmissionsDbContext).Assembly.FullName))
            .Options;

        return new AdmissionsDbContext(options);
    }

    [TestMethod]
    public async Task SeedAndFullEntityGraph_PersistsWithAutoIncrementIntIdsInMySql()
    {
        var csb = new MySqlConnectionStringBuilder(GetConnectionString());
        var dbName = string.IsNullOrWhiteSpace(csb.Database) ? "admissions_db" : csb.Database;
        csb.Database = string.Empty;
        await using (var serverConn = new MySqlConnection(csb.ConnectionString))
        {
            await serverConn.OpenAsync();
            await using var cmd = serverConn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE IF NOT EXISTS `{dbName.Replace("`", "``")}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
            await cmd.ExecuteNonQueryAsync();
        }

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
        await DbSeeder.SeedAsync(db, new PlainTextPasswordHasher());

        var program = await db.Programs.Include(p => p.Organization).OrderBy(p => p.Id).FirstAsync();
        var admin = await db.Users.OrderBy(u => u.Id).FirstAsync(u => u.Role == UserRole.Admin);
        Assert.AreEqual(1, program.Id);
        Assert.AreEqual(1, admin.Id);
        Assert.AreEqual("Admin123!", admin.Password);

        var testUser = new User
        {
            Email = $"itest_{Guid.NewGuid():N}@applicant.local",
            Password = new PlainTextPasswordHasher().Hash("TestPass123!"),
            Role = UserRole.Applicant
        };

        int createdAppId = 0;

        try
        {
            db.Users.Add(testUser);
            await db.SaveChangesAsync();
            Assert.IsTrue(testUser.Id > 0);

            var testApplicant = new Applicant
            {
                UserId = testUser.Id,
                LastName = "Интеграционный",
                FirstName = "Тест",
                Snils = "999-888-777 66",
                EducationBase = EducationBase.Grade9,
                AverageCertificateScore = 4.90m
            };
            db.Applicants.Add(testApplicant);
            await db.SaveChangesAsync();

            var testApp = new Domain.Entities.Application
            {
                ApplicantId = testApplicant.Id,
                ProgramId = program.Id,
                Priority = 1,
                OriginalSubmitted = true,
                Status = ApplicationStatus.Submitted,
                SubmittedAt = DateTime.UtcNow
            };
            db.Applications.Add(testApp);
            await db.SaveChangesAsync();
            createdAppId = testApp.Id;

            var testDoc = new Document
            {
                ApplicantId = testApplicant.Id,
                ApplicationId = testApp.Id,
                DocumentType = DocumentType.Certificate,
                FileName = "attestat.pdf",
                StoredFileName = "test.pdf",
                FilePath = "2026/12/test.pdf",
                ContentType = "application/pdf",
                FileSizeBytes = 1024
            };
            db.Documents.Add(testDoc);
            await db.SaveChangesAsync();

            var testOcr = new RecognizedData
            {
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
                ApplicationId = testApp.Id,
                OldStatus = ApplicationStatus.Submitted,
                NewStatus = ApplicationStatus.Accepted,
                ChangedBy = admin.Id,
                ChangedByName = "Тестовый администратор",
                Comment = "Интеграционная проверка MySQL"
            };
            db.RecognizedData.Add(testOcr);
            db.ApplicationHistory.Add(testHistory);
            await db.SaveChangesAsync();

            var loaded = await db.Applications
                .AsNoTracking()
                .Include(a => a.Applicant)
                .Include(a => a.Program).ThenInclude(p => p.Organization)
                .Include(a => a.Documents).ThenInclude(d => d.RecognizedData)
                .Include(a => a.History)
                .FirstOrDefaultAsync(a => a.Id == testApp.Id);

            Assert.IsNotNull(loaded);
            Assert.IsTrue(loaded.Id > 0);
            Assert.AreEqual("Интеграционный", loaded.Applicant.LastName);
            Assert.AreEqual(4.90m, loaded.Applicant.AverageCertificateScore);
            Assert.AreEqual(1, loaded.Documents.Count);
            Assert.IsNotNull(loaded.Documents.First().RecognizedData);
            Assert.IsTrue(loaded.Documents.First().RecognizedData!.IsConfirmed);
            Assert.AreEqual(1, loaded.History.Count);
        }
        finally
        {
            if (createdAppId > 0)
            {
                var hist = await db.ApplicationHistory.Where(h => h.ApplicationId == createdAppId).ToListAsync();
                db.ApplicationHistory.RemoveRange(hist);
            }
            if (testUser.Id > 0)
            {
                var u = await db.Users.FirstOrDefaultAsync(x => x.Id == testUser.Id);
                if (u != null) db.Users.Remove(u);
            }
            await db.SaveChangesAsync();
        }
    }
}
