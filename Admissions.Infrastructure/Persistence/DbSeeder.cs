using Admissions.Application.Interfaces;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Admissions.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(AdmissionsDbContext db, IPasswordHasher passwordHasher, CancellationToken cancellationToken = default)
    {
        if (!await db.SystemSettings.AnyAsync(cancellationToken))
        {
            db.SystemSettings.Add(new SystemSetting
            {
                Id = Guid.NewGuid(),
                CampaignName = "Приёмная кампания СПО 2026",
                IsAdmissionOpen = true,
                MaxApplicationsPerApplicant = 10,
                ReceptionDeadline = new DateOnly(2026, 8, 15),
                RequireOcrConfirmationBeforeSubmit = true,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (await db.Users.AnyAsync(cancellationToken))
            return;

        // 1. Educational Organizations
        var org1 = new EducationalOrganization
        {
            Id = Guid.NewGuid(),
            Name = "Уральский политехнический колледж — Межрегиональный центр компетенций",
            ShortName = "УПК-МЦК",
            City = "Екатеринбург",
            Address = "ул. Ленина, д. 89",
            IsActive = true
        };

        var org2 = new EducationalOrganization
        {
            Id = Guid.NewGuid(),
            Name = "Колледж информационных технологий, экономики и права",
            ShortName = "КИТЭП",
            City = "Екатеринбург",
            Address = "ул. Мира, д. 42",
            IsActive = true
        };

        db.EducationalOrganizations.AddRange(org1, org2);

        // 2. SPO Programs
        var progIsp9 = new StudyProgram
        {
            Id = Guid.NewGuid(),
            OrganizationId = org1.Id,
            Code = "09.02.07",
            Name = "Информационные системы и программирование",
            EducationLevel = "СПО",
            BaseEducation = EducationBase.Grade9,
            EducationForm = EducationForm.FullTime,
            EducationBasis = EducationBasis.Budget,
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
            Id = Guid.NewGuid(),
            OrganizationId = org1.Id,
            Code = "09.02.07",
            Name = "Информационные системы и программирование",
            EducationLevel = "СПО",
            BaseEducation = EducationBase.Grade11,
            EducationForm = EducationForm.FullTime,
            EducationBasis = EducationBasis.Paid,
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
            Id = Guid.NewGuid(),
            OrganizationId = org1.Id,
            Code = "09.02.06",
            Name = "Сетевое и системное администрирование",
            EducationLevel = "СПО",
            BaseEducation = EducationBase.Grade9,
            EducationForm = EducationForm.FullTime,
            EducationBasis = EducationBasis.Budget,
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
            Id = Guid.NewGuid(),
            OrganizationId = org2.Id,
            Code = "10.02.05",
            Name = "Обеспечение информационной безопасности автоматизированных систем",
            EducationLevel = "СПО",
            BaseEducation = EducationBase.Grade9,
            EducationForm = EducationForm.FullTime,
            EducationBasis = EducationBasis.Budget,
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
            Id = Guid.NewGuid(),
            OrganizationId = org2.Id,
            Code = "38.02.01",
            Name = "Экономика и бухгалтерский учёт (по отраслям)",
            EducationLevel = "СПО",
            BaseEducation = EducationBase.Grade11,
            EducationForm = EducationForm.Extramural,
            EducationBasis = EducationBasis.Paid,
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
            Id = Guid.NewGuid(),
            OrganizationId = org1.Id,
            Code = "23.02.07",
            Name = "Техническое обслуживание и ремонт двигателей, систем и агрегатов автомобилей",
            EducationLevel = "СПО",
            BaseEducation = EducationBase.Grade9,
            EducationForm = EducationForm.FullTime,
            EducationBasis = EducationBasis.Budget,
            DurationMonths = 46,
            BudgetSeats = 25,
            PaidSeats = 10,
            RequiresMedicalCertificate = true,
            RequiresEntranceTest = false,
            Description = "Диагностика и ремонт транспортных средств. Требуется медицинская справка формы 086/у.",
            IsActive = true
        };

        db.Programs.AddRange(progIsp9, progIsp11, progNet, progSec, progEcon, progAuto);

        // 3. Admin and Officer Users
        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            Email = "admin@admissions.local",
            PasswordHash = passwordHasher.Hash("Admin123!"),
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddDays(-10)
        };

        var officerUser = new User
        {
            Id = Guid.NewGuid(),
            Email = "officer@admissions.local",
            PasswordHash = passwordHasher.Hash("Officer123!"),
            Role = UserRole.Officer,
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddDays(-10)
        };

        db.Users.AddRange(adminUser, officerUser);

        db.Employees.AddRange(
            new Employee
            {
                Id = Guid.NewGuid(),
                UserId = adminUser.Id,
                FullName = "Сидорова Елена Владимировна",
                Position = "Администратор ИС приёмной комиссии",
                Department = "ИТ-отдел"
            },
            new Employee
            {
                Id = Guid.NewGuid(),
                UserId = officerUser.Id,
                FullName = "Петров Алексей Сергеевич",
                Position = "Ответственный секретарь приёмной комиссии",
                Department = "Приёмная комиссия"
            });

        // 4. Demo Applicants
        var applicantHash = passwordHasher.Hash("Applicant123!");

        var user1 = new User { Id = Guid.NewGuid(), Email = "ivanov@applicant.local", PasswordHash = applicantHash, Role = UserRole.Applicant, CreatedAt = DateTime.UtcNow.AddDays(-5) };
        var user2 = new User { Id = Guid.NewGuid(), Email = "smirnova@applicant.local", PasswordHash = applicantHash, Role = UserRole.Applicant, CreatedAt = DateTime.UtcNow.AddDays(-4) };
        var user3 = new User { Id = Guid.NewGuid(), Email = "kuznetsov@applicant.local", PasswordHash = applicantHash, Role = UserRole.Applicant, CreatedAt = DateTime.UtcNow.AddDays(-3) };
        db.Users.AddRange(user1, user2, user3);

        var app1 = new Applicant
        {
            Id = Guid.NewGuid(),
            UserId = user1.Id,
            LastName = "Иванов",
            FirstName = "Артём",
            MiddleName = "Дмитриевич",
            BirthDate = new DateOnly(2010, 4, 12),
            Gender = Gender.Male,
            Phone = "+7 (912) 345-67-89",
            Address = "г. Екатеринбург, ул. Малышева, д. 15, кв. 44",
            Snils = "142-839-201 44",
            PassportSeriesNumber = "6524 481920",
            PassportIssuedBy = "ГУ МВД России по Свердловской области",
            PassportIssueDate = new DateOnly(2024, 5, 20),
            EducationBase = EducationBase.Grade9,
            PreviousSchoolName = "МАОУ СОШ № 18 г. Екатеринбурга",
            CertificateNumber = "06600012345678",
            CertificateIssueDate = new DateOnly(2026, 6, 25),
            AverageCertificateScore = 4.82m
        };

        var app2 = new Applicant
        {
            Id = Guid.NewGuid(),
            UserId = user2.Id,
            LastName = "Смирнова",
            FirstName = "Анна",
            MiddleName = "Сергеевна",
            BirthDate = new DateOnly(2010, 8, 3),
            Gender = Gender.Female,
            Phone = "+7 (922) 111-22-33",
            Address = "г. Верхняя Пышма, пр. Успенский, д. 40, кв. 12",
            Snils = "165-412-890 12",
            PassportSeriesNumber = "6524 774105",
            PassportIssuedBy = "ОУФМС России по Свердловской области",
            PassportIssueDate = new DateOnly(2024, 9, 10),
            EducationBase = EducationBase.Grade9,
            PreviousSchoolName = "МБОУ Лицей № 3",
            CertificateNumber = "06600098765432",
            CertificateIssueDate = new DateOnly(2026, 6, 24),
            AverageCertificateScore = 4.55m
        };

        var app3 = new Applicant
        {
            Id = Guid.NewGuid(),
            UserId = user3.Id,
            LastName = "Кузнецов",
            FirstName = "Максим",
            MiddleName = "Олегович",
            BirthDate = new DateOnly(2008, 2, 19),
            Gender = Gender.Male,
            Phone = "+7 (904) 555-77-99",
            Address = "г. Нижний Тагил, ул. Строителей, д. 7, кв. 9",
            Snils = "198-304-551 07",
            PassportSeriesNumber = "6522 330912",
            EducationBase = EducationBase.Grade11,
            PreviousSchoolName = "МАОУ Гимназия № 18",
            CertificateNumber = "06611122334455",
            CertificateIssueDate = new DateOnly(2026, 6, 26),
            AverageCertificateScore = 4.20m
        };

        db.Applicants.AddRange(app1, app2, app3);

        // 5. Demo Applications & History
        var appl1 = new Domain.Entities.Application
        {
            Id = Guid.NewGuid(),
            ApplicantId = app1.Id,
            ProgramId = progIsp9.Id,
            Priority = 1,
            OriginalSubmitted = true,
            Status = ApplicationStatus.Accepted,
            Comment = "Документы проверены. Оригинал аттестата принят.",
            CreatedAt = DateTime.UtcNow.AddDays(-4),
            SubmittedAt = DateTime.UtcNow.AddDays(-4),
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };

        var appl2 = new Domain.Entities.Application
        {
            Id = Guid.NewGuid(),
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
            Id = Guid.NewGuid(),
            ApplicantId = app2.Id,
            ProgramId = progIsp9.Id,
            Priority = 1,
            OriginalSubmitted = false,
            Status = ApplicationStatus.UnderReview,
            Comment = "Участвует в конкурсе по среднему баллу аттестата.",
            CreatedAt = DateTime.UtcNow.AddDays(-3),
            SubmittedAt = DateTime.UtcNow.AddDays(-3),
            UpdatedAt = DateTime.UtcNow.AddDays(-2)
        };

        var appl4 = new Domain.Entities.Application
        {
            Id = Guid.NewGuid(),
            ApplicantId = app3.Id,
            ProgramId = progEcon.Id,
            Priority = 1,
            OriginalSubmitted = false,
            Status = ApplicationStatus.NeedsCorrection,
            Comment = "Загрузите читаемый скан аттестата и уточните кем выдан паспорт.",
            CreatedAt = DateTime.UtcNow.AddDays(-2),
            SubmittedAt = DateTime.UtcNow.AddDays(-2),
            UpdatedAt = DateTime.UtcNow.AddHours(-12)
        };

        db.Applications.AddRange(appl1, appl2, appl3, appl4);

        db.ApplicationHistory.AddRange(
            new ApplicationHistory
            {
                Id = Guid.NewGuid(),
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
                Id = Guid.NewGuid(),
                ApplicationId = appl1.Id,
                OldStatus = ApplicationStatus.Submitted,
                NewStatus = ApplicationStatus.Accepted,
                ChangedBy = officerUser.Id,
                ChangedByName = "Петров Алексей Сергеевич",
                ChangedAt = DateTime.UtcNow.AddDays(-1),
                Comment = "Документы проверены. Оригинал аттестата принят."
            },
            new ApplicationHistory
            {
                Id = Guid.NewGuid(),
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
                Id = Guid.NewGuid(),
                ApplicationId = appl3.Id,
                OldStatus = ApplicationStatus.Submitted,
                NewStatus = ApplicationStatus.UnderReview,
                ChangedBy = officerUser.Id,
                ChangedByName = "Петров Алексей Сергеевич",
                ChangedAt = DateTime.UtcNow.AddDays(-2),
                Comment = "Взято в работу сотрудником приёмной комиссии."
            },
            new ApplicationHistory
            {
                Id = Guid.NewGuid(),
                ApplicationId = appl4.Id,
                OldStatus = ApplicationStatus.Submitted,
                NewStatus = ApplicationStatus.NeedsCorrection,
                ChangedBy = officerUser.Id,
                ChangedByName = "Петров Алексей Сергеевич",
                ChangedAt = DateTime.UtcNow.AddHours(-12),
                Comment = "Загрузите читаемый скан аттестата и уточните кем выдан паспорт."
            });

        await db.SaveChangesAsync(cancellationToken);
    }
}
