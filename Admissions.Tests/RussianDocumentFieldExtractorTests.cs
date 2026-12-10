using Admissions.Domain.Enums;
using Admissions.Infrastructure.Ocr;

namespace Admissions.Tests;

[TestClass]
public class RussianDocumentFieldExtractorTests
{
    private readonly RussianDocumentFieldExtractor _extractor = new();

    [TestMethod]
    public void ExtractFields_Passport_ExtractsFieldsWithoutFabricatingMissingOnes()
    {
        const string sample = """
            РОССИЙСКАЯ ФЕДЕРАЦИЯ
            Фамилия: СОКОЛОВ
            Имя: ДМИТРИЙ
            Отчество: ИГОРЕВИЧ
            Пол: МУЖ.
            Дата рождения: 14.07.2009
            Серия 65 24 Номер 882314
            Кем выдан: ГУ МВД РОССИИ ПО СВЕРДЛОВСКОЙ ОБЛАСТИ
            Дата выдачи: 21.08.2023
            """;

        var result = _extractor.ExtractFields(sample, DocumentType.Passport);

        Assert.AreEqual("Соколов", result.LastName);
        Assert.AreEqual("Дмитрий", result.FirstName);
        Assert.AreEqual("Игоревич", result.MiddleName);
        Assert.AreEqual("2009-07-14", result.BirthDate);
        Assert.AreEqual("Male", result.Gender);
        Assert.AreEqual("6524 882314", result.PassportSeriesNumber);
        Assert.AreEqual("2023-08-21", result.PassportIssueDate);
        Assert.IsTrue(result.PassportIssuedBy!.Contains("СВЕРДЛОВСКОЙ ОБЛАСТИ"));
        Assert.IsNull(result.Snils);
        Assert.IsNull(result.InstitutionName);
    }

    [TestMethod]
    public void ExtractFields_PassportUnlabeledOcrWithSpacedDate_ExtractsNameAndDate()
    {
        const string sample = """
            ПЕТРОВА
            ЕЛЕНА
            ВЛАДИМИРОВНА
            ЖЕН. 06.02. 1978
            ГОР. КРИВОЙ РОГ
            """;

        var result = _extractor.ExtractFields(sample, DocumentType.Passport);

        Assert.AreEqual("Петрова", result.LastName);
        Assert.AreEqual("Елена", result.FirstName);
        Assert.AreEqual("Владимировна", result.MiddleName);
        Assert.AreEqual("Female", result.Gender);
        Assert.AreEqual("1978-02-06", result.BirthDate);
    }

    [TestMethod]
    public void ExtractFields_Certificate_ExtractsGradesAndComputesAverageScore()
    {
        const string sample = """
            АТТЕСТАТ об основном общем образовании
            Номер документа: 06600055443322
            Дата выдачи: 25.06.2026
            Наименование учебного заведения: МАОУ СОШ № 45 г. Екатеринбурга
            ФИО: Волкова Дарья Павловна
            Русский язык - 5
            Алгебра - 5
            Геометрия - 4
            Информатика - 5
            Физика - 4
            """;

        var result = _extractor.ExtractFields(sample, DocumentType.Certificate);

        Assert.AreEqual("Волкова", result.LastName);
        Assert.AreEqual("Дарья", result.FirstName);
        Assert.AreEqual("Павловна", result.MiddleName);
        Assert.AreEqual("06600055443322", result.DocumentNumber);
        Assert.AreEqual("2026-06-25", result.IssueDate);
        Assert.AreEqual("Grade9", result.EducationBase);
        Assert.AreEqual(5, result.Grades.Count);
        Assert.AreEqual(4.60m, result.CalculatedAverageScore);
    }

    [TestMethod]
    public void ExtractFields_EmptyText_LeavesAllFieldsNull()
    {
        var result = _extractor.ExtractFields("", DocumentType.Passport);

        Assert.IsNull(result.LastName);
        Assert.IsNull(result.FirstName);
        Assert.IsNull(result.PassportSeriesNumber);
        Assert.IsNull(result.CalculatedAverageScore);
        Assert.AreEqual(0, result.Grades.Count);
    }
}
