using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Admissions.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeSchemaAndTwoFactor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Users: Password -> PasswordHash + TwoFactorCodes
            migrationBuilder.RenameColumn(
                name: "Password",
                table: "Users",
                newName: "PasswordHash");

            migrationBuilder.AlterColumn<string>(
                name: "PasswordHash",
                table: "Users",
                type: "varchar(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(255)",
                oldMaxLength: 255)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TwoFactorCodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    ChallengeToken = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Code = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ExpiresAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    IsUsed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TwoFactorCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TwoFactorCodes_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_TwoFactorCodes_ChallengeToken",
                table: "TwoFactorCodes",
                column: "ChallengeToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TwoFactorCodes_UserId_CreatedAt",
                table: "TwoFactorCodes",
                columns: new[] { "UserId", "CreatedAt" });

            // 2. 3NF Lookup Tables & Subjects + Groups
            migrationBuilder.CreateTable(
                name: "EducationLevels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationLevels", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "StudyBases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudyBases", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "EducationForms",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationForms", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "EducationBases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationBases", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Subjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Code = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Subjects", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Groups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SubjectId = table.Column<int>(type: "int", nullable: false),
                    AdmissionYear = table.Column<int>(type: "int", nullable: false),
                    Course = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Groups_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "EducationLevels",
                columns: new[] { "Id", "Name" },
                values: new object[] { 1, "СПО" });

            migrationBuilder.InsertData(
                table: "StudyBases",
                columns: new[] { "Id", "Code", "Name" },
                values: new object[,]
                {
                    { 1, "Grade9", "На базе 9 классов" },
                    { 2, "Grade11", "На базе 11 классов" }
                });

            migrationBuilder.InsertData(
                table: "EducationForms",
                columns: new[] { "Id", "Code", "Name" },
                values: new object[,]
                {
                    { 1, "FullTime", "Очная" },
                    { 2, "PartTime", "Очно-заочная" },
                    { 3, "Extramural", "Заочная" }
                });

            migrationBuilder.InsertData(
                table: "EducationBases",
                columns: new[] { "Id", "Code", "Name" },
                values: new object[,]
                {
                    { 1, "Budget", "Бюджет" },
                    { 2, "Paid", "Платное" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_EducationLevels_Name",
                table: "EducationLevels",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudyBases_Code",
                table: "StudyBases",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EducationForms_Code",
                table: "EducationForms",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EducationBases_Code",
                table: "EducationBases",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_Code",
                table: "Subjects",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Groups_Name",
                table: "Groups",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Groups_SubjectId",
                table: "Groups",
                column: "SubjectId");

            // 3. Migrate Programs into 3NF before dropping old columns
            migrationBuilder.Sql(@"
                INSERT INTO `Subjects` (`Code`, `Name`)
                SELECT p.`Code`, MIN(p.`Name`)
                FROM `Programs` p
                GROUP BY p.`Code`
                ORDER BY MIN(p.`Id`);

                INSERT IGNORE INTO `EducationLevels` (`Name`)
                SELECT DISTINCT `EducationLevel`
                FROM `Programs`
                WHERE `EducationLevel` IS NOT NULL AND `EducationLevel` <> '';
            ");

            migrationBuilder.DropForeignKey(
                name: "FK_Programs_EducationalOrganizations_OrganizationId",
                table: "Programs");

            migrationBuilder.Sql(@"
                SET @idx := (
                    SELECT INDEX_NAME FROM INFORMATION_SCHEMA.STATISTICS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Programs' AND COLUMN_NAME = 'Code'
                    LIMIT 1
                );
                SET @sql := IF(@idx IS NOT NULL, CONCAT('ALTER TABLE `Programs` DROP INDEX `', @idx, '`'), 'SELECT 1');
                PREPARE stmt FROM @sql;
                EXECUTE stmt;
                DEALLOCATE PREPARE stmt;
            ");

            migrationBuilder.AddColumn<int>(
                name: "SubjectId",
                table: "Programs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EducationLevelId",
                table: "Programs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StudyBaseId",
                table: "Programs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EducationFormId",
                table: "Programs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EducationBasisId",
                table: "Programs",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
                UPDATE `Programs` p
                JOIN `Subjects` s ON s.`Code` = p.`Code`
                SET p.`SubjectId` = s.`Id`;

                UPDATE `Programs` p
                JOIN `EducationLevels` l ON l.`Name` = p.`EducationLevel`
                SET p.`EducationLevelId` = l.`Id`;
                UPDATE `Programs` SET `EducationLevelId` = 1 WHERE `EducationLevelId` IS NULL;

                UPDATE `Programs` p
                JOIN `StudyBases` sb ON sb.`Code` = p.`BaseEducation`
                SET p.`StudyBaseId` = sb.`Id`;
                UPDATE `Programs` SET `StudyBaseId` = 1 WHERE `StudyBaseId` IS NULL;

                UPDATE `Programs` p
                JOIN `EducationForms` ef ON ef.`Code` = p.`EducationForm`
                SET p.`EducationFormId` = ef.`Id`;
                UPDATE `Programs` SET `EducationFormId` = 1 WHERE `EducationFormId` IS NULL;

                UPDATE `Programs` p
                JOIN `EducationBases` eb ON eb.`Code` = p.`EducationBasis`
                SET p.`EducationBasisId` = eb.`Id`;
                UPDATE `Programs` SET `EducationBasisId` = 1 WHERE `EducationBasisId` IS NULL;
            ");

            migrationBuilder.AlterColumn<int>(
                name: "SubjectId",
                table: "Programs",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "EducationLevelId",
                table: "Programs",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "StudyBaseId",
                table: "Programs",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "EducationFormId",
                table: "Programs",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "EducationBasisId",
                table: "Programs",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.DropColumn(name: "Name", table: "Programs");
            migrationBuilder.DropColumn(name: "Code", table: "Programs");
            migrationBuilder.DropColumn(name: "EducationLevel", table: "Programs");
            migrationBuilder.DropColumn(name: "BaseEducation", table: "Programs");
            migrationBuilder.DropColumn(name: "EducationForm", table: "Programs");
            migrationBuilder.DropColumn(name: "EducationBasis", table: "Programs");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_SubjectId",
                table: "Programs",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_EducationLevelId",
                table: "Programs",
                column: "EducationLevelId");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_StudyBaseId",
                table: "Programs",
                column: "StudyBaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_EducationFormId",
                table: "Programs",
                column: "EducationFormId");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_EducationBasisId",
                table: "Programs",
                column: "EducationBasisId");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_Composite",
                table: "Programs",
                columns: new[] { "OrganizationId", "SubjectId", "StudyBaseId", "EducationFormId", "EducationBasisId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Programs_EducationalOrganizations_OrganizationId",
                table: "Programs",
                column: "OrganizationId",
                principalTable: "EducationalOrganizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Programs_Subjects_SubjectId",
                table: "Programs",
                column: "SubjectId",
                principalTable: "Subjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Programs_EducationLevels_EducationLevelId",
                table: "Programs",
                column: "EducationLevelId",
                principalTable: "EducationLevels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Programs_StudyBases_StudyBaseId",
                table: "Programs",
                column: "StudyBaseId",
                principalTable: "StudyBases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Programs_EducationForms_EducationFormId",
                table: "Programs",
                column: "EducationFormId",
                principalTable: "EducationForms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Programs_EducationBases_EducationBasisId",
                table: "Programs",
                column: "EducationBasisId",
                principalTable: "EducationBases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // 4. Applicants +IsStudent & move documents + grade 9/11 base into ApplicantDocumentsData
            migrationBuilder.AddColumn<bool>(
                name: "IsStudent",
                table: "Applicants",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Applicants_IsStudent",
                table: "Applicants",
                column: "IsStudent");

            migrationBuilder.CreateTable(
                name: "ApplicantDocumentsData",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ApplicantId = table.Column<int>(type: "int", nullable: false),
                    Snils = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PassportSeriesNumber = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PassportIssuedBy = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PassportIssueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    StudyBaseId = table.Column<int>(type: "int", nullable: true),
                    PreviousSchoolName = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CertificateNumber = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CertificateIssueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    AverageCertificateScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicantDocumentsData", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicantDocumentsData_Applicants_ApplicantId",
                        column: x => x.ApplicantId,
                        principalTable: "Applicants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicantDocumentsData_StudyBases_StudyBaseId",
                        column: x => x.StudyBaseId,
                        principalTable: "StudyBases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicantDocumentsData_ApplicantId",
                table: "ApplicantDocumentsData",
                column: "ApplicantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicantDocumentsData_Snils",
                table: "ApplicantDocumentsData",
                column: "Snils");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicantDocumentsData_StudyBaseId",
                table: "ApplicantDocumentsData",
                column: "StudyBaseId");

            migrationBuilder.Sql(@"
                INSERT INTO `ApplicantDocumentsData`
                    (`ApplicantId`, `Snils`, `PassportSeriesNumber`, `PassportIssuedBy`, `PassportIssueDate`,
                     `StudyBaseId`, `PreviousSchoolName`, `CertificateNumber`, `CertificateIssueDate`,
                     `AverageCertificateScore`, `UpdatedAt`)
                SELECT
                    a.`Id`, a.`Snils`, a.`PassportSeriesNumber`, a.`PassportIssuedBy`, a.`PassportIssueDate`,
                    sb.`Id`, a.`PreviousSchoolName`, a.`CertificateNumber`, a.`CertificateIssueDate`,
                    a.`AverageCertificateScore`, a.`UpdatedAt`
                FROM `Applicants` a
                LEFT JOIN `StudyBases` sb ON sb.`Code` = a.`EducationBase`;
            ");

            migrationBuilder.DropIndex(
                name: "IX_Applicants_Snils",
                table: "Applicants");

            migrationBuilder.DropColumn(name: "Snils", table: "Applicants");
            migrationBuilder.DropColumn(name: "PassportSeriesNumber", table: "Applicants");
            migrationBuilder.DropColumn(name: "PassportIssuedBy", table: "Applicants");
            migrationBuilder.DropColumn(name: "PassportIssueDate", table: "Applicants");
            migrationBuilder.DropColumn(name: "EducationBase", table: "Applicants");
            migrationBuilder.DropColumn(name: "PreviousSchoolName", table: "Applicants");
            migrationBuilder.DropColumn(name: "CertificateNumber", table: "Applicants");
            migrationBuilder.DropColumn(name: "CertificateIssueDate", table: "Applicants");
            migrationBuilder.DropColumn(name: "AverageCertificateScore", table: "Applicants");

            // 5. ApplicationEnrollments table & backfill for existing non-draft applications
            migrationBuilder.CreateTable(
                name: "ApplicationEnrollments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ApplicationId = table.Column<int>(type: "int", nullable: false),
                    ApplicantId = table.Column<int>(type: "int", nullable: false),
                    ProgramId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GroupId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationEnrollments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationEnrollments_Applicants_ApplicantId",
                        column: x => x.ApplicantId,
                        principalTable: "Applicants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationEnrollments_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationEnrollments_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ApplicationEnrollments_Programs_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "Programs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEnrollments_ApplicantId_ProgramId",
                table: "ApplicationEnrollments",
                columns: new[] { "ApplicantId", "ProgramId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEnrollments_ApplicationId",
                table: "ApplicationEnrollments",
                column: "ApplicationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEnrollments_GroupId",
                table: "ApplicationEnrollments",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEnrollments_ProgramId",
                table: "ApplicationEnrollments",
                column: "ProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEnrollments_Status",
                table: "ApplicationEnrollments",
                column: "Status");

            migrationBuilder.Sql(@"
                INSERT INTO `ApplicationEnrollments`
                    (`ApplicationId`, `ApplicantId`, `ProgramId`, `Status`, `GroupId`, `UpdatedAt`)
                SELECT
                    ap.`Id`,
                    ap.`ApplicantId`,
                    ap.`ProgramId`,
                    CASE ap.`Status`
                        WHEN 'Accepted' THEN 'Accepted'
                        WHEN 'Rejected' THEN 'Rejected'
                        WHEN 'Enrolled' THEN 'Enrolled'
                        ELSE 'Submitted'
                    END,
                    NULL,
                    ap.`UpdatedAt`
                FROM `Applications` ap
                WHERE ap.`Status` <> 'Draft';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ApplicationEnrollments");
            migrationBuilder.DropTable(name: "ApplicantDocumentsData");
            migrationBuilder.DropTable(name: "Groups");
            migrationBuilder.DropTable(name: "TwoFactorCodes");

            migrationBuilder.DropForeignKey(name: "FK_Programs_Subjects_SubjectId", table: "Programs");
            migrationBuilder.DropForeignKey(name: "FK_Programs_EducationLevels_EducationLevelId", table: "Programs");
            migrationBuilder.DropForeignKey(name: "FK_Programs_StudyBases_StudyBaseId", table: "Programs");
            migrationBuilder.DropForeignKey(name: "FK_Programs_EducationForms_EducationFormId", table: "Programs");
            migrationBuilder.DropForeignKey(name: "FK_Programs_EducationBases_EducationBasisId", table: "Programs");

            migrationBuilder.DropIndex(name: "IX_Programs_SubjectId", table: "Programs");
            migrationBuilder.DropIndex(name: "IX_Programs_EducationLevelId", table: "Programs");
            migrationBuilder.DropIndex(name: "IX_Programs_StudyBaseId", table: "Programs");
            migrationBuilder.DropIndex(name: "IX_Programs_EducationFormId", table: "Programs");
            migrationBuilder.DropIndex(name: "IX_Programs_EducationBasisId", table: "Programs");
            migrationBuilder.DropIndex(name: "IX_Programs_Composite", table: "Programs");

            migrationBuilder.DropColumn(name: "SubjectId", table: "Programs");
            migrationBuilder.DropColumn(name: "EducationLevelId", table: "Programs");
            migrationBuilder.DropColumn(name: "StudyBaseId", table: "Programs");
            migrationBuilder.DropColumn(name: "EducationFormId", table: "Programs");
            migrationBuilder.DropColumn(name: "EducationBasisId", table: "Programs");

            migrationBuilder.AddColumn<string>(name: "Name", table: "Programs", type: "varchar(250)", maxLength: 250, nullable: false, defaultValue: "").Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "Code", table: "Programs", type: "varchar(30)", maxLength: 30, nullable: false, defaultValue: "").Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "EducationLevel", table: "Programs", type: "varchar(50)", maxLength: 50, nullable: false, defaultValue: "СПО").Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "BaseEducation", table: "Programs", type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "Grade9").Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "EducationForm", table: "Programs", type: "varchar(30)", maxLength: 30, nullable: false, defaultValue: "FullTime").Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "EducationBasis", table: "Programs", type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "Budget").Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.DropTable(name: "Subjects");
            migrationBuilder.DropTable(name: "EducationLevels");
            migrationBuilder.DropTable(name: "StudyBases");
            migrationBuilder.DropTable(name: "EducationForms");
            migrationBuilder.DropTable(name: "EducationBases");

            migrationBuilder.DropIndex(name: "IX_Applicants_IsStudent", table: "Applicants");
            migrationBuilder.DropColumn(name: "IsStudent", table: "Applicants");

            migrationBuilder.AddColumn<string>(name: "Snils", table: "Applicants", type: "varchar(20)", maxLength: 20, nullable: true).Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "PassportSeriesNumber", table: "Applicants", type: "varchar(30)", maxLength: 30, nullable: true).Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "PassportIssuedBy", table: "Applicants", type: "varchar(300)", maxLength: 300, nullable: true).Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<DateOnly>(name: "PassportIssueDate", table: "Applicants", type: "date", nullable: true);
            migrationBuilder.AddColumn<string>(name: "EducationBase", table: "Applicants", type: "varchar(20)", maxLength: 20, nullable: true).Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "PreviousSchoolName", table: "Applicants", type: "varchar(300)", maxLength: 300, nullable: true).Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<string>(name: "CertificateNumber", table: "Applicants", type: "varchar(60)", maxLength: 60, nullable: true).Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.AddColumn<DateOnly>(name: "CertificateIssueDate", table: "Applicants", type: "date", nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "AverageCertificateScore", table: "Applicants", type: "decimal(4,2)", precision: 4, scale: 2, nullable: true);

            migrationBuilder.RenameColumn(name: "PasswordHash", table: "Users", newName: "Password");
        }
    }
}
