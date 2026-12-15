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
    public async Task SeedAndNormalized3NFGraph_PersistsWithHashedPasswordsAndEnrollmentsInMySql()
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
        var hasher = new Pbkdf2PasswordHasher();
        await db.Database.MigrateAsync();
        await DbSeeder.SeedAsync(db, hasher);

        var program = await db.Programs
            .Include(p => p.Organization)
            .Include(p => p.Subject)
            .Include(p => p.StudyBase)
            .OrderBy(p => p.Id)
            .FirstAsync();
        var group = await db.Groups.FirstAsync(g => g.SubjectId == program.SubjectId);
        var admin = await db.Users.OrderBy(u => u.Id).FirstAsync(u => u.Role == UserRole.Admin);

        Assert.AreEqual(1, program.Id);
        Assert.AreEqual(1, admin.Id);
        Assert.IsTrue(hasher.IsHashed(admin.PasswordHash));
        Assert.IsTrue(hasher.Verify("Admin123!", admin.PasswordHash));

        var testUser = new User
        {
            Email = $"itest_{Guid.NewGuid():N}@applicant.local",
            PasswordHash = hasher.Hash("TestPass123!"),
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
                IsStudent = true,
                LivesInDormitory = true
            };
            db.Applicants.Add(testApplicant);
            await db.SaveChangesAsync();

            db.DormitoryRequests.Add(new DormitoryRequest
            {
                ApplicantId = testApplicant.Id,
                PreferredRoomType = "Стандарт (2-3 места)",
                HasBenefit = true,
                Status = DormitoryRequestStatus.Approved
            });

            var roleToken = new RoleToken
            {
                Token = $"RT-TEST-{Guid.NewGuid():N}",
                TargetRole = UserRole.Officer,
                IssuedByUserId = admin.Id,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                IsUsed = true,
                UsedByUserId = testUser.Id,
                UsedAt = DateTime.UtcNow
            };
            db.RoleTokens.Add(roleToken);

            var apiToken = new ApiToken
            {
                Name = "Интеграционный постоянный токен",
                Token = $"API-TEST-{Guid.NewGuid():N}",
                Role = UserRole.Admin,
                CreatedByUserId = admin.Id,
                IsRevoked = false
            };
            db.ApiTokens.Add(apiToken);
            await db.SaveChangesAsync();

            var testDocsData = new ApplicantDocumentsData
            {
                ApplicantId = testApplicant.Id,
                Snils = "999-888-777 66",
                StudyBaseId = 1,
                AverageCertificateScore = 4.90m
            };
            db.ApplicantDocumentsData.Add(testDocsData);
            await db.SaveChangesAsync();

            var testApp = new Domain.Entities.Application
            {
                ApplicantId = testApplicant.Id,
                ProgramId = program.Id,
                Priority = 1,
                OriginalSubmitted = true,
                Status = ApplicationStatus.Enrolled,
                SubmittedAt = DateTime.UtcNow
            };
            db.Applications.Add(testApp);
            await db.SaveChangesAsync();
            createdAppId = testApp.Id;

            var testEnrollment = new ApplicationEnrollment
            {
                ApplicationId = testApp.Id,
                ApplicantId = testApplicant.Id,
                ProgramId = program.Id,
                Status = EnrollmentStatus.Enrolled,
                GroupId = group.Id
            };
            db.ApplicationEnrollments.Add(testEnrollment);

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
                NewStatus = ApplicationStatus.Enrolled,
                ChangedBy = admin.Id,
                ChangedByName = "Тестовый администратор",
                Comment = "Интеграционная проверка 3НФ и зачисления в группу"
            };
            db.RecognizedData.Add(testOcr);
            db.ApplicationHistory.Add(testHistory);
            await db.SaveChangesAsync();

            var loaded = await db.Applications
                .AsNoTracking()
                .Include(a => a.Applicant).ThenInclude(ap => ap.DocumentsData).ThenInclude(d => d!.StudyBase)
                .Include(a => a.Applicant).ThenInclude(ap => ap.DormitoryRequests)
                .Include(a => a.Program).ThenInclude(p => p.Organization)
                .Include(a => a.Program).ThenInclude(p => p.Subject)
                .Include(a => a.Enrollment).ThenInclude(e => e!.Group)
                .Include(a => a.Documents).ThenInclude(d => d.RecognizedData)
                .Include(a => a.History)
                .FirstOrDefaultAsync(a => a.Id == testApp.Id);

            Assert.IsNotNull(loaded);
            Assert.IsTrue(loaded.Id > 0);
            Assert.IsTrue(loaded.Applicant.IsStudent);
            Assert.IsTrue(loaded.Applicant.LivesInDormitory);
            Assert.AreEqual(1, loaded.Applicant.DormitoryRequests.Count);
            Assert.AreEqual("Интеграционный", loaded.Applicant.LastName);
            Assert.IsNotNull(loaded.Applicant.DocumentsData);
            Assert.AreEqual(4.90m, loaded.Applicant.DocumentsData.AverageCertificateScore);
            Assert.AreEqual(EducationBase.Grade9, loaded.Applicant.DocumentsData.StudyBase!.Code);
            Assert.IsNotNull(loaded.Enrollment);
            Assert.AreEqual(EnrollmentStatus.Enrolled, loaded.Enrollment.Status);
            Assert.AreEqual(group.Name, loaded.Enrollment.Group!.Name);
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
                var ats = await db.ApiTokens.Where(at => at.Token.StartsWith("API-TEST-")).ToListAsync();
                db.ApiTokens.RemoveRange(ats);
                var rts = await db.RoleTokens.Where(rt => rt.UsedByUserId == testUser.Id).ToListAsync();
                db.RoleTokens.RemoveRange(rts);
                var u = await db.Users.FirstOrDefaultAsync(x => x.Id == testUser.Id);
                if (u != null) db.Users.Remove(u);
            }
            await db.SaveChangesAsync();
        }
    }
}
