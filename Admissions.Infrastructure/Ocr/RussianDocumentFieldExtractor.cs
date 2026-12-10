using System.Text.RegularExpressions;
using Admissions.Application.DTOs.Ocr;
using Admissions.Application.Interfaces;
using Admissions.Domain.Enums;

namespace Admissions.Infrastructure.Ocr;

public partial class RussianDocumentFieldExtractor : IDocumentFieldExtractor
{
    public RecognizedFieldsDto ExtractFields(string rawText, DocumentType documentType)
    {
        var result = new RecognizedFieldsDto();
        if (string.IsNullOrWhiteSpace(rawText))
            return result;

        var normalized = Regex.Replace(rawText.Replace("\r\n", "\n"), @"[ \t]+", " ").Trim();

        // Extract SNILS wherever present
        var snilsMatch = SnilsRegex().Match(normalized);
        if (snilsMatch.Success)
        {
            result.Snils = $"{snilsMatch.Groups[1].Value}-{snilsMatch.Groups[2].Value}-{snilsMatch.Groups[3].Value} {snilsMatch.Groups[4].Value}";
        }

        if (documentType == DocumentType.Passport)
        {
            ExtractPassportFields(normalized, result);
        }
        else if (documentType == DocumentType.Certificate)
        {
            ExtractCertificateFields(normalized, result);
        }
        else
        {
            // For SNILS / Other, try labeled personal fields without fabricating
            ExtractCommonPersonalFields(normalized, result);
        }

        return result;
    }

    private static void ExtractPassportFields(string text, RecognizedFieldsDto result)
    {
        ExtractCommonPersonalFields(text, result);

        // Passport series & number: 12 34 567890, 1234 567890, or "Серия 12 34 Номер 567890"
        var seriesNum = PassportSeriesNumberRegex().Match(text);
        if (seriesNum.Success)
        {
            result.PassportSeriesNumber = $"{seriesNum.Groups[1].Value}{seriesNum.Groups[2].Value} {seriesNum.Groups[3].Value}";
        }
        else
        {
            var combined = Regex.Match(text, @"Серия\s*[:№\-]?\s*(\d{2})\s*(\d{2})[,;\s]+Номер\s*[:№\-]?\s*(\d{6})", RegexOptions.IgnoreCase);
            if (combined.Success)
            {
                result.PassportSeriesNumber = $"{combined.Groups[1].Value}{combined.Groups[2].Value} {combined.Groups[3].Value}";
            }
            else
            {
                var labeledSeries = Regex.Match(text, @"Серия\s*[:№\-]?\s*(\d{2}\s*\d{2})\b", RegexOptions.IgnoreCase);
                var labeledNumber = Regex.Match(text, @"Номер\s*[:№\-]?\s*(\d{6})\b", RegexOptions.IgnoreCase);
                if (labeledSeries.Success && labeledNumber.Success)
                {
                    var s = Regex.Replace(labeledSeries.Groups[1].Value, @"\D", "");
                    var n = Regex.Replace(labeledNumber.Groups[1].Value, @"\D", "");
                    if (s.Length == 4 && n.Length == 6)
                        result.PassportSeriesNumber = $"{s} {n}";
                }
            }
        }

        var issuedBy = Regex.Match(text, @"(?:Паспорт\s+выдан|Кем\s+выдан|Выдан)\s*[:\-]?\s*([^\n]+)", RegexOptions.IgnoreCase);
        if (issuedBy.Success)
            result.PassportIssuedBy = CleanValue(issuedBy.Groups[1].Value);

        var issueDate = Regex.Match(text, @"Дата\s+выдачи\s*[:\-]?\s*(\d{2}\s*\.\s*\d{2}\s*\.\s*\d{4})", RegexOptions.IgnoreCase);
        if (issueDate.Success)
            result.PassportIssueDate = ConvertRuDateToIso(issueDate.Groups[1].Value);

        // Fallback: if BirthDate wasn't labeled, look for a plausible birth date (1940..2018)
        if (string.IsNullOrWhiteSpace(result.BirthDate))
        {
            foreach (Match m in DateWithSpacesRegex().Matches(text))
            {
                var iso = ConvertRuDateToIso(m.Value);
                if (iso != null && iso != result.PassportIssueDate &&
                    DateOnly.TryParse(iso, out var d) && d.Year is >= 1940 and <= 2018)
                {
                    result.BirthDate = iso;
                    break;
                }
            }
        }

        // Fallback: detect consecutive uppercase/single-word Russian lines when OCR omits field labels
        if (string.IsNullOrWhiteSpace(result.LastName) && string.IsNullOrWhiteSpace(result.FirstName))
        {
            ExtractUnlabeledPassportNames(text, result);
        }
    }

    private static void ExtractCertificateFields(string text, RecognizedFieldsDto result)
    {
        ExtractCommonPersonalFields(text, result);

        var fio = Regex.Match(text, @"(?:ФИО|Выдан[о]?\s*(?:\(\s*кому\s*\))?|Настоящий\s+аттестат\s+выдан)\s*[:\-]?\s*([А-ЯЁ][а-яё\-]+\s+[А-ЯЁ][а-яё\-]+(?:\s+[А-ЯЁ][а-яё\-]+)?)", RegexOptions.IgnoreCase);
        if (fio.Success)
        {
            result.FullName = CleanValue(fio.Groups[1].Value);
            SplitFullNameIfMissing(result.FullName, result);
        }
        else if (!string.IsNullOrWhiteSpace(result.LastName) && !string.IsNullOrWhiteSpace(result.FirstName))
        {
            result.FullName = string.Join(" ", new[] { result.LastName, result.FirstName, result.MiddleName }.Where(x => !string.IsNullOrWhiteSpace(x)));
        }

        var instMatch = Regex.Match(text, @"(?:Наименование\s+(?:учебного\s+заведения|организации)|Окончил[а]?\s*(?:в\s*\d{4}\s*году)?)\s*[:\-]?\s*([^\n]+)", RegexOptions.IgnoreCase);
        if (instMatch.Success)
        {
            result.InstitutionName = CleanValue(instMatch.Groups[1].Value);
        }
        else
        {
            var orgLine = Regex.Match(text, @"^.*?\b(?:МБОУ|МАОУ|МОУ|ГБОУ|ЧОУ|ГАПОУ|ГБПОУ|СОШ|Гимназия|Лицей|Школа|Колледж|Техникум)\b[^\n]*", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            if (orgLine.Success)
                result.InstitutionName = CleanValue(orgLine.Value);
        }

        var issueDate = Regex.Match(text, @"Дата\s+выдачи\s*[:\-]?\s*(\d{2}\.\d{2}\.\d{4})", RegexOptions.IgnoreCase);
        if (issueDate.Success)
            result.IssueDate = ConvertRuDateToIso(issueDate.Groups[1].Value);

        var certNum14 = Regex.Match(text, @"\b(\d{14})\b");
        if (certNum14.Success)
        {
            result.DocumentNumber = certNum14.Groups[1].Value;
        }
        else
        {
            var docNum = Regex.Match(text, @"(?:Номер\s+документа|Аттестат\s*№|№\s*документа|Серия\s+и\s+номер)\s*[:\-]?\s*([A-Za-zА-Яа-я0-9\-\s]{5,25})", RegexOptions.IgnoreCase);
            if (docNum.Success)
                result.DocumentNumber = CleanValue(docNum.Groups[1].Value);
        }

        if (Regex.IsMatch(text, @"основном\s+общем|9\s*класс", RegexOptions.IgnoreCase))
            result.EducationBase = "Grade9";
        else if (Regex.IsMatch(text, @"среднем\s+общем|11\s*класс", RegexOptions.IgnoreCase))
            result.EducationBase = "Grade11";

        // Parse grades: Subject [-: ] 3|4|5 or text rating
        var grades = new List<CertificateGradeDto>();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length < 4 || line.Length > 90) continue;

            var gradeMatch = Regex.Match(line, @"^(?<subj>[А-ЯЁA-Za-z][А-ЯЁа-яёA-Za-z\s,\.\-\(\)]{2,55}?)\s*(?:[-–—:]|\s{2,})\s*(?<num>[345])(?:\s*\([^)]+\)|\s+(?:отлично|хорошо|удовлетворительно))?\s*$", RegexOptions.IgnoreCase);
            if (gradeMatch.Success && int.TryParse(gradeMatch.Groups["num"].Value, out var score))
            {
                var subject = CleanValue(gradeMatch.Groups["subj"].Value);
                if (!IsMetadataLabel(subject))
                    grades.Add(new CertificateGradeDto { Subject = subject, Grade = score });
                continue;
            }

            var wordMatch = Regex.Match(line, @"^(?<subj>[А-ЯЁ][А-ЯЁа-яё\s,\.\-\(\)]{2,55}?)\s*(?:[-–—:]|\s{2,})\s*(?<word>отлично|хорошо|удовлетворительно)\s*$", RegexOptions.IgnoreCase);
            if (wordMatch.Success)
            {
                var subject = CleanValue(wordMatch.Groups["subj"].Value);
                var mapped = wordMatch.Groups["word"].Value.ToLowerInvariant() switch
                {
                    "отлично" => 5,
                    "хорошо" => 4,
                    "удовлетворительно" => 3,
                    _ => 0
                };
                if (mapped >= 3 && !IsMetadataLabel(subject))
                    grades.Add(new CertificateGradeDto { Subject = subject, Grade = mapped });
            }
        }

        if (grades.Count > 0)
        {
            result.Grades = grades;
            result.CalculatedAverageScore = Math.Round((decimal)grades.Average(g => g.Grade), 2);
        }
    }

    private static void ExtractCommonPersonalFields(string text, RecognizedFieldsDto result)
    {
        var last = LabeledNameRegex("Фамилия").Match(text);
        if (last.Success) result.LastName = NormalizeName(last.Groups[1].Value);

        var first = LabeledNameRegex("Имя").Match(text);
        if (first.Success) result.FirstName = NormalizeName(first.Groups[1].Value);

        var middle = LabeledNameRegex("Отчество").Match(text);
        if (middle.Success) result.MiddleName = NormalizeName(middle.Groups[1].Value);

        if (string.IsNullOrWhiteSpace(result.LastName))
        {
            var fio = Regex.Match(text, @"ФИО\s*[:\-]?\s*([А-ЯЁ][а-яёА-ЯЁ\-]+\s+[А-ЯЁ][а-яёА-ЯЁ\-]+(?:\s+[А-ЯЁ][а-яёА-ЯЁ\-]+)?)", RegexOptions.IgnoreCase);
            if (fio.Success)
                SplitFullNameIfMissing(fio.Groups[1].Value, result);
        }

        var birth = Regex.Match(text, @"Дата\s+рождения\s*[:\-]?\s*(\d{2}\s*\.\s*\d{2}\s*\.\s*\d{4})", RegexOptions.IgnoreCase);
        if (birth.Success)
            result.BirthDate = ConvertRuDateToIso(birth.Groups[1].Value);

        if (Regex.IsMatch(text, @"(?:Пол\s*[:\-]?\s*)?\b(?:МУЖ\.?|МУЖСКОЙ)\b", RegexOptions.IgnoreCase))
            result.Gender = "Male";
        else if (Regex.IsMatch(text, @"(?:Пол\s*[:\-]?\s*)?\b(?:ЖЕН\.?|ЖЕНСКИЙ)\b", RegexOptions.IgnoreCase))
            result.Gender = "Female";
    }

    private static void SplitFullNameIfMissing(string? fullName, RecognizedFieldsDto result)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return;
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 1 && string.IsNullOrWhiteSpace(result.LastName)) result.LastName = NormalizeName(parts[0]);
        if (parts.Length >= 2 && string.IsNullOrWhiteSpace(result.FirstName)) result.FirstName = NormalizeName(parts[1]);
        if (parts.Length >= 3 && string.IsNullOrWhiteSpace(result.MiddleName)) result.MiddleName = NormalizeName(parts[2]);
    }

    private static string? ConvertRuDateToIso(string ddMmYyyy)
    {
        var compact = Regex.Replace(ddMmYyyy, @"\s+", "");
        if (DateOnly.TryParseExact(compact, "dd.MM.yyyy", out var parsed))
            return parsed.ToString("yyyy-MM-dd");
        return null;
    }

    private static void ExtractUnlabeledPassportNames(string text, RecognizedFieldsDto result)
    {
        var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "РОССИЙСКАЯ", "ФЕДЕРАЦИЯ", "ПАСПОРТ", "ВЫДАН", "ОТДЕЛОМ", "ОТДЕЛЕНИЕМ",
            "МВД", "УФМС", "ОУФМС", "РОССИИ", "ПО", "ГОР", "ОБЛ", "КРАЙ", "РЕСП",
            "МУЖ", "ЖЕН", "ПОЛ", "ДАТА", "РОЖДЕНИЯ", "МЕСТО", "КОД", "ПОДРАЗДЕЛЕНИЯ",
            "ФАМИЛИЯ", "ИМЯ", "ОТЧЕСТВО", "УКРАИНСКАЯ", "РЕСПУБЛИКА", "СССР", "СЕРИЯ", "НОМЕР"
        };

        var candidates = new List<string>();
        foreach (var rawLine in text.Split('\n'))
        {
            var cleaned = Regex.Replace(rawLine, @"[^А-ЯЁа-яё\- ]", " ").Trim();
            var tokens = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 2 && !stopWords.Contains(t))
                .ToList();

            if (tokens.Count == 1 && tokens[0].All(c => char.IsUpper(c) || c == '-'))
            {
                candidates.Add(NormalizeName(tokens[0]));
            }
            else if (candidates.Count >= 2)
            {
                break;
            }
        }

        if (candidates.Count >= 3)
        {
            result.LastName = candidates[0];
            result.FirstName = candidates[1];
            result.MiddleName = candidates[2];
        }
        else if (candidates.Count == 2)
        {
            var second = candidates[1].ToUpperInvariant();
            if (second.EndsWith("ОВНА") || second.EndsWith("ЕВНА") || second.EndsWith("ИЧНА") ||
                second.EndsWith("ОВИЧ") || second.EndsWith("ЕВИЧ") || second.EndsWith("ИЧ"))
            {
                result.FirstName = candidates[0];
                result.MiddleName = candidates[1];
            }
            else
            {
                result.LastName = candidates[0];
                result.FirstName = candidates[1];
            }
        }
    }

    private static string NormalizeName(string value)
    {
        var clean = CleanValue(value);
        if (string.IsNullOrEmpty(clean)) return clean;
        if (clean.All(c => !char.IsLetter(c) || char.IsUpper(c)))
            return char.ToUpper(clean[0]) + clean[1..].ToLower();
        return clean;
    }

    private static string CleanValue(string raw) =>
        Regex.Replace(raw, @"\s+", " ").Trim(' ', ':', ';', ',', '.', '«', '»', '"');

    private static bool IsMetadataLabel(string subject)
    {
        var lower = subject.ToLowerInvariant();
        return lower.Contains("серия") || lower.Contains("номер") || lower.Contains("дата") ||
               lower.Contains("год") || lower.Contains("класс") || lower.Contains("аттестат") ||
               lower.Contains("код");
    }

    private static Regex LabeledValueRegex(string label) =>
        new($@"{label}\s*[:\-]?\s*([^\n]+)", RegexOptions.IgnoreCase);

    private static Regex LabeledNameRegex(string label) =>
        new($@"{label}\s*[:\-]?\s*([А-ЯЁA-Z][А-ЯЁа-яёA-Za-z\-]+)", RegexOptions.IgnoreCase);

    [GeneratedRegex(@"\b(\d{3})[-\s]?(\d{3})[-\s]?(\d{3})[-\s]?(\d{2})\b")]
    private static partial Regex SnilsRegex();

    [GeneratedRegex(@"\b(\d{2})\s*(\d{2})\s+(\d{6})\b")]
    private static partial Regex PassportSeriesNumberRegex();

    [GeneratedRegex(@"\b\d{2}\s*\.\s*\d{2}\s*\.\s*\d{4}\b")]
    private static partial Regex DateWithSpacesRegex();
}
