using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(AdmissionsDbContext db, IPasswordHasher passwordHasher, CancellationToken cancellationToken = default)
    {
        // Re-hash any legacy plain-text passwords migrated from earlier builds
        var usersToRehash = await db.Users
            .Where(u => !u.PasswordHash.StartsWith("PBKDF2$"))
            .ToListAsync(cancellationToken);

        if (usersToRehash.Count > 0)
        {
            foreach (var u in usersToRehash)
            {
                u.PasswordHash = passwordHasher.Hash(u.PasswordHash);
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.SystemSettings.AnyAsync(cancellationToken))
        {
            db.SystemSettings.Add(new SystemSetting
            {
                CampaignName = "Приёмная кампания СПО 2026",
                IsAdmissionOpen = true,
                MaxApplicationsPerApplicant = 10,
                ReceptionDeadline = new DateOnly(2026, 8, 15),
                RequireOcrConfirmationBeforeSubmit = true,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        // Ensure lookup tables exist if empty (normally seeded via EF HasData)
        if (!await db.EducationLevels.AnyAsync(cancellationToken))
        {
            db.EducationLevels.Add(new EducationLevelLookup { Id = 1, Name = "СПО" });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.StudyBases.AnyAsync(cancellationToken))
        {
            db.StudyBases.AddRange(
                new StudyBase { Id = 1, Code = EducationBase.Grade9, Name = "На базе 9 классов" },
                new StudyBase { Id = 2, Code = EducationBase.Grade11, Name = "На базе 11 классов" });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.EducationForms.AnyAsync(cancellationToken))
        {
            db.EducationForms.AddRange(
                new EducationFormLookup { Id = 1, Code = EducationForm.FullTime, Name = "Очная" },
                new EducationFormLookup { Id = 2, Code = EducationForm.PartTime, Name = "Очно-заочная" },
                new EducationFormLookup { Id = 3, Code = EducationForm.Extramural, Name = "Заочная" });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.EducationBases.AnyAsync(cancellationToken))
        {
            db.EducationBases.AddRange(
                new EducationBasisLookup { Id = 1, Code = EducationBasis.Budget, Name = "Бюджет" },
                new EducationBasisLookup { Id = 2, Code = EducationBasis.Paid, Name = "Платное" });
            await db.SaveChangesAsync(cancellationToken);
        }

        // Seed Subjects & Groups if missing (also supports migrated DB)
        if (!await db.Subjects.AnyAsync(cancellationToken))
        {
            db.Subjects.AddRange(
                new Subject { Code = "09.02.07", Name = "Информационные системы и программирование" },
                new Subject { Code = "09.02.06", Name = "Сетевое и системное администрирование" },
                new Subject { Code = "10.02.05", Name = "Обеспечение информационной безопасности автоматизированных систем" },
                new Subject { Code = "38.02.01", Name = "Экономика и бухгалтерский учёт (по отраслям)" },
                new Subject { Code = "23.02.07", Name = "Техническое обслуживание и ремонт двигателей, систем и агрегатов автомобилей" });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.Groups.AnyAsync(cancellationToken))
        {
            var subjects = await db.Subjects.ToListAsync(cancellationToken);
            int? FindSubject(string code) => subjects.FirstOrDefault(s => s.Code == code)?.Id;

            var gList = new List<StudentGroup>();
            if (FindSubject("09.02.07") is int sIsp)
                gList.Add(new StudentGroup { Name = "ИСП-11", SubjectId = sIsp, AdmissionYear = 2026, Course = 1 });
            if (FindSubject("09.02.06") is int sNet)
                gList.Add(new StudentGroup { Name = "СА-11", SubjectId = sNet, AdmissionYear = 2026, Course = 1 });
            if (FindSubject("10.02.05") is int sSec)
                gList.Add(new StudentGroup { Name = "ИБ-11", SubjectId = sSec, AdmissionYear = 2026, Course = 1 });
            if (FindSubject("38.02.01") is int sEc)
                gList.Add(new StudentGroup { Name = "ЭК-11", SubjectId = sEc, AdmissionYear = 2026, Course = 1 });
            if (FindSubject("23.02.07") is int sAu)
                gList.Add(new StudentGroup { Name = "ТОА-11", SubjectId = sAu, AdmissionYear = 2026, Course = 1 });

            if (gList.Count > 0)
            {
                db.Groups.AddRange(gList);
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        if (await db.Users.AnyAsync(cancellationToken))
            return;

        // 1. Educational Organizations (Id = 1, 2)
        var org1 = new EducationalOrganization
        {
            Name = "Уральский политехнический колледж — Межрегиональный центр компетенций",
            ShortName = "УПК-МЦК",
            City = "Екатеринбург",
            Address = "ул. Ленина, д. 89",
            IsActive = true
        };

        var org2 = new EducationalOrganization
        {
            Name = "Колледж информационных технологий, экономики и права",
            ShortName = "КИТЭП",
            City = "Екатеринбург",
            Address = "ул. Мира, д. 42",
            IsActive = true
        };

        db.EducationalOrganizations.AddRange(org1, org2);
        await db.SaveChangesAsync(cancellationToken);

        var allSubjects = await db.Subjects.ToDictionaryAsync(s => s.Code, s => s.Id, cancellationToken);
        var allGroups = await db.Groups.ToListAsync(cancellationToken);

        // 2. SPO Programs (3NF referencing Subjects and lookup tables)
        var progIsp9 = new StudyProgram
        {
            OrganizationId = org1.Id,
            SubjectId = allSubjects["09.02.07"],
            EducationLevelId = 1,
            StudyBaseId = 1,      // Grade9
            EducationFormId = 1,  // FullTime
            EducationBasisId = 1, // Budget
            DurationMonths = 46,
            BudgetSeats = 25,
            PaidSeats = 15,
            RequiresMedicalCertificate = false,
            RequiresEntranceTest = false,
            Description = "Подготовка разработчиков программного обеспечения, веб-сервисов и баз данных (на базе 9 классов).",
            IsActive = true
        };

        var progIsp11 = new StudyProgram
        {
            OrganizationId = org1.Id,
            SubjectId = allSubjects["09.02.07"],
            EducationLevelId = 1,
            StudyBaseId = 2,      // Grade11
            EducationFormId = 1,  // FullTime
            EducationBasisId = 2, // Paid
            DurationMonths = 34,
            BudgetSeats = 0,
            PaidSeats = 25,
            RequiresMedicalCertificate = false,
            RequiresEntranceTest = false,
            Description = "Ускоренная подготовка программистов и системных аналитиков (на базе 11 классов).",
            IsActive = true
        };

        var progNet = new StudyProgram
        {
            OrganizationId = org1.Id,
            SubjectId = allSubjects["09.02.06"],
            EducationLevelId = 1,
            StudyBaseId = 1,
            EducationFormId = 1,
            EducationBasisId = 1,
            DurationMonths = 46,
            BudgetSeats = 25,
            PaidSeats = 10,
            RequiresMedicalCertificate = false,
            RequiresEntranceTest = false,
            Description = "Администрирование корпоративных сетей, Linux/Windows-серверов и облачной инфраструктуры.",
            IsActive = true
        };

        var progSec = new StudyProgram
        {
            OrganizationId = org2.Id,
            SubjectId = allSubjects["10.02.05"],
            EducationLevelId = 1,
            StudyBaseId = 1,
            EducationFormId = 1,
            EducationBasisId = 1,
            DurationMonths = 46,
            BudgetSeats = 20,
            PaidSeats = 10,
            RequiresMedicalCertificate = false,
            RequiresEntranceTest = false,
            Description = "Защита данных, аудит безопасности и эксплуатация криптографических средств.",
            IsActive = true
        };

        var progEcon = new StudyProgram
        {
            OrganizationId = org2.Id,
            SubjectId = allSubjects["38.02.01"],
            EducationLevelId = 1,
            StudyBaseId = 2,
            EducationFormId = 3,  // Extramural
            EducationBasisId = 2, // Paid
            DurationMonths = 22,
            BudgetSeats = 0,
            PaidSeats = 30,
            RequiresMedicalCertificate = false,
            RequiresEntranceTest = false,
            Description = "Финансовый учёт, налогообложение и аудит (заочная форма).",
            IsActive = true
        };

        var progAuto = new StudyProgram
        {
            OrganizationId = org1.Id,
            SubjectId = allSubjects["23.02.07"],
            EducationLevelId = 1,
            StudyBaseId = 1,
            EducationFormId = 1,
            EducationBasisId = 1,
            DurationMonths = 46,
            BudgetSeats = 25,
            PaidSeats = 10,
            RequiresMedicalCertificate = true,
            RequiresEntranceTest = false,
            Description = "Диагностика и ремонт транспортных средств. Требуется медицинская справка формы 086/у.",
            IsActive = true
        };

        db.Programs.AddRange(progIsp9, progIsp11, progNet, progSec, progEcon, progAuto);
        await db.SaveChangesAsync(cancellationToken);

        // 3. Admin, Officer & Applicant Users (PBKDF2 hashed passwords)
        var adminUser = new User
        {
            Email = "admin@admissions.local",
            PasswordHash = passwordHasher.Hash("Admin123!"),
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddDays(-10)
        };

        var officerUser = new User
        {
            Email = "officer@admissions.local",
            PasswordHash = passwordHasher.Hash("Officer123!"),
            Role = UserRole.Officer,
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddDays(-10)
        };

        var user1 = new User { Email = "ivanov@applicant.local", PasswordHash = passwordHasher.Hash("Applicant123!"), Role = UserRole.Applicant, CreatedAt = DateTime.UtcNow.AddDays(-5) };
        var user2 = new User { Email = "smirnova@applicant.local", PasswordHash = passwordHasher.Hash("Applicant123!"), Role = UserRole.Applicant, CreatedAt = DateTime.UtcNow.AddDays(-4) };
        var user3 = new User { Email = "kuznetsov@applicant.local", PasswordHash = passwordHasher.Hash("Applicant123!"), Role = UserRole.Applicant, CreatedAt = DateTime.UtcNow.AddDays(-3) };

        db.Users.AddRange(adminUser, officerUser, user1, user2, user3);
        await db.SaveChangesAsync(cancellationToken);

        db.Employees.AddRange(
            new Employee
            {
                UserId = adminUser.Id,
                FullName = "Сидорова Елена Владимировна",
                Position = "Администратор ИС приёмной комиссии",
                Department = "ИТ-отдел"
            },
            new Employee
            {
                UserId = officerUser.Id,
                FullName = "Петров Алексей Сергеевич",
                Position = "Ответственный секретарь приёмной комиссии",
                Department = "Приёмная комиссия"
            });

        var app1 = new Applicant
        {
            UserId = user1.Id,
            LastName = "Иванов",
            FirstName = "Артём",
            MiddleName = "Дмитриевич",
            BirthDate = new DateOnly(2010, 4, 12),
            Gender = Gender.Male,
            Phone = "+7 (912) 345-67-89",
            Address = "г. Екатеринбург, ул. Малышева, д. 15, кв. 44",
            IsStudent = true, // Зачислен в группу ИСП-11
            LivesInDormitory = true
        };

        var app2 = new Applicant
        {
            UserId = user2.Id,
            LastName = "Смирнова",
            FirstName = "Анна",
            MiddleName = "Сергеевна",
            BirthDate = new DateOnly(2010, 8, 3),
            Gender = Gender.Female,
            Phone = "+7 (922) 111-22-33",
            Address = "г. Верхняя Пышма, пр. Успенский, д. 40, кв. 12",
            IsStudent = false
        };

        var app3 = new Applicant
        {
            UserId = user3.Id,
            LastName = "Кузнецов",
            FirstName = "Максим",
            MiddleName = "Олегович",
            BirthDate = new DateOnly(2008, 2, 19),
            Gender = Gender.Male,
            Phone = "+7 (904) 555-77-99",
            Address = "г. Нижний Тагил, ул. Строителей, д. 7, кв. 9",
            IsStudent = false
        };

        db.Applicants.AddRange(app1, app2, app3);
        await db.SaveChangesAsync(cancellationToken);

        db.ApplicantDocumentsData.AddRange(
            new ApplicantDocumentsData
            {
                ApplicantId = app1.Id,
                Snils = "142-839-201 44",
                PassportSeriesNumber = "6524 481920",
                PassportIssuedBy = "ГУ МВД России по Свердловской области",
                PassportIssueDate = new DateOnly(2024, 5, 20),
                StudyBaseId = 1,
                PreviousSchoolName = "МАОУ СОШ № 18 г. Екатеринбурга",
                CertificateNumber = "06600012345678",
                CertificateIssueDate = new DateOnly(2026, 6, 25),
                AverageCertificateScore = 4.82m
            },
            new ApplicantDocumentsData
            {
                ApplicantId = app2.Id,
                Snils = "165-412-890 12",
                PassportSeriesNumber = "6524 774105",
                PassportIssuedBy = "ОУФМС России по Свердловской области",
                PassportIssueDate = new DateOnly(2024, 9, 10),
                StudyBaseId = 1,
                PreviousSchoolName = "МБОУ Лицей № 3",
                CertificateNumber = "06600098765432",
                CertificateIssueDate = new DateOnly(2026, 6, 24),
                AverageCertificateScore = 4.55m
            },
            new ApplicantDocumentsData
            {
                ApplicantId = app3.Id,
                Snils = "198-304-551 07",
                PassportSeriesNumber = "6522 330912",
                StudyBaseId = 2,
                PreviousSchoolName = "МАОУ Гимназия № 18",
                CertificateNumber = "06611122334455",
                CertificateIssueDate = new DateOnly(2026, 6, 26),
                AverageCertificateScore = 4.20m
            });
        await db.SaveChangesAsync(cancellationToken);

        // 4. Demo Applications, Enrollment table & History
        var ispGroupId = allGroups.FirstOrDefault(g => g.SubjectId == allSubjects["09.02.07"])?.Id;

        var appl1 = new Domain.Entities.Application
        {
            ApplicantId = app1.Id,
            ProgramId = progIsp9.Id,
            Priority = 1,
            OriginalSubmitted = true,
            Status = ApplicationStatus.Enrolled,
            Comment = "Зачислен в группу ИСП-11 по конкурсу аттестатов.",
            CreatedAt = DateTime.UtcNow.AddDays(-4),
            SubmittedAt = DateTime.UtcNow.AddDays(-4),
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };

        var appl2 = new Domain.Entities.Application
        {
            ApplicantId = app1.Id,
            ProgramId = progNet.Id,
            Priority = 2,
            OriginalSubmitted = true,
            Status = ApplicationStatus.Submitted,
            Comment = "Запасной приоритет на бюджетное место.",
            CreatedAt = DateTime.UtcNow.AddDays(-4),
            SubmittedAt = DateTime.UtcNow.AddDays(-4),
            UpdatedAt = DateTime.UtcNow.AddDays(-4)
        };

        var appl3 = new Domain.Entities.Application
        {
            ApplicantId = app2.Id,
            ProgramId = progIsp9.Id,
            Priority = 1,
            OriginalSubmitted = false,
            Status = ApplicationStatus.Accepted,
            Comment = "Документы проверены и приняты к конкурсу.",
            CreatedAt = DateTime.UtcNow.AddDays(-3),
            SubmittedAt = DateTime.UtcNow.AddDays(-3),
            UpdatedAt = DateTime.UtcNow.AddDays(-2)
        };

        var appl4 = new Domain.Entities.Application
        {
            ApplicantId = app3.Id,
            ProgramId = progEcon.Id,
            Priority = 1,
            OriginalSubmitted = false,
            Status = ApplicationStatus.Rejected,
            Comment = "Не предоставлен читаемый скан аттестата в установленный срок.",
            CreatedAt = DateTime.UtcNow.AddDays(-2),
            SubmittedAt = DateTime.UtcNow.AddDays(-2),
            UpdatedAt = DateTime.UtcNow.AddHours(-12)
        };

        db.Applications.AddRange(appl1, appl2, appl3, appl4);
        await db.SaveChangesAsync(cancellationToken);

        db.ApplicationEnrollments.AddRange(
            new ApplicationEnrollment
            {
                ApplicationId = appl1.Id,
                ApplicantId = app1.Id,
                ProgramId = progIsp9.Id,
                Status = EnrollmentStatus.Enrolled,
                GroupId = ispGroupId,
                UpdatedAt = DateTime.UtcNow.AddDays(-1)
            },
            new ApplicationEnrollment
            {
                ApplicationId = appl2.Id,
                ApplicantId = app1.Id,
                ProgramId = progNet.Id,
                Status = EnrollmentStatus.Submitted,
                GroupId = null,
                UpdatedAt = DateTime.UtcNow.AddDays(-4)
            },
            new ApplicationEnrollment
            {
                ApplicationId = appl3.Id,
                ApplicantId = app2.Id,
                ProgramId = progIsp9.Id,
                Status = EnrollmentStatus.Accepted,
                GroupId = null,
                UpdatedAt = DateTime.UtcNow.AddDays(-2)
            },
            new ApplicationEnrollment
            {
                ApplicationId = appl4.Id,
                ApplicantId = app3.Id,
                ProgramId = progEcon.Id,
                Status = EnrollmentStatus.Rejected,
                GroupId = null,
                UpdatedAt = DateTime.UtcNow.AddHours(-12)
            });

        db.ApplicationHistory.AddRange(
            new ApplicationHistory
            {
                ApplicationId = appl1.Id,
                OldStatus = ApplicationStatus.Draft,
                NewStatus = ApplicationStatus.Submitted,
                ChangedBy = user1.Id,
                ChangedByName = "Иванов Артём Дмитриевич",
                ChangedAt = DateTime.UtcNow.AddDays(-4),
                Comment = "Заявление подано абитуриентом."
            },
            new ApplicationHistory
            {
                ApplicationId = appl1.Id,
                OldStatus = ApplicationStatus.Submitted,
                NewStatus = ApplicationStatus.Enrolled,
                ChangedBy = officerUser.Id,
                ChangedByName = "Петров Алексей Сергеевич",
                ChangedAt = DateTime.UtcNow.AddDays(-1),
                Comment = "Зачислен в группу ИСП-11."
            },
            new ApplicationHistory
            {
                ApplicationId = appl3.Id,
                OldStatus = ApplicationStatus.Draft,
                NewStatus = ApplicationStatus.Submitted,
                ChangedBy = user2.Id,
                ChangedByName = "Смирнова Анна Сергеевна",
                ChangedAt = DateTime.UtcNow.AddDays(-3),
                Comment = "Заявление подано абитуриентом."
            },
            new ApplicationHistory
            {
                ApplicationId = appl3.Id,
                OldStatus = ApplicationStatus.Submitted,
                NewStatus = ApplicationStatus.Accepted,
                ChangedBy = officerUser.Id,
                ChangedByName = "Петров Алексей Сергеевич",
                ChangedAt = DateTime.UtcNow.AddDays(-2),
                Comment = "Документы проверены и приняты к конкурсу."
            },
            new ApplicationHistory
            {
                ApplicationId = appl4.Id,
                OldStatus = ApplicationStatus.Submitted,
                NewStatus = ApplicationStatus.Rejected,
                ChangedBy = officerUser.Id,
                ChangedByName = "Петров Алексей Сергеевич",
                ChangedAt = DateTime.UtcNow.AddHours(-12),
                Comment = "Не предоставлен читаемый скан аттестата в установленный срок."
            });

        db.DormitoryRequests.Add(new DormitoryRequest
        {
            ApplicantId = app1.Id,
            PreferredRoomType = "Стандарт (2-3 места)",
            HasBenefit = false,
            Comment = "Иногородний студент 1 курса, требуется место на учебный год.",
            Status = DormitoryRequestStatus.Approved,
            ReviewedByUserId = officerUser.Id,
            ReviewComment = "Заселён в общежитие №1, комната 204.",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
