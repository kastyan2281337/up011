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
            ExtractCommonPersonalFields(normalized, result);
        }

        return result;
    }

    private static void ExtractPassportFields(string text, RecognizedFieldsDto result)
    {
        ExtractCommonPersonalFields(text, result);

        // 1. Parse Russian internal passport MRZ first (most accurate on real photos!)
        var mrzFields = ExtractRussianPassportMrz(text);
        if (!string.IsNullOrWhiteSpace(mrzFields.LastName)) result.LastName = mrzFields.LastName;
        if (!string.IsNullOrWhiteSpace(mrzFields.FirstName)) result.FirstName = mrzFields.FirstName;
        if (!string.IsNullOrWhiteSpace(mrzFields.MiddleName)) result.MiddleName = mrzFields.MiddleName;
        if (!string.IsNullOrWhiteSpace(mrzFields.BirthDate)) result.BirthDate = mrzFields.BirthDate;
        if (!string.IsNullOrWhiteSpace(mrzFields.Gender)) result.Gender = mrzFields.Gender;
        if (!string.IsNullOrWhiteSpace(mrzFields.PassportSeriesNumber)) result.PassportSeriesNumber = mrzFields.PassportSeriesNumber;
        if (!string.IsNullOrWhiteSpace(mrzFields.PassportIssueDate)) result.PassportIssueDate = mrzFields.PassportIssueDate;

        // 2. Passport series & number from text / vertical strip fallback
        if (string.IsNullOrWhiteSpace(result.PassportSeriesNumber))
        {
            var vertMatch = Regex.Match(text, @"Серия\s+и\s+номер(?:\s*\(верт\.\))?\s*[:\-]?\s*(\d{2})\s*(\d{2})\s*(\d{6})", RegexOptions.IgnoreCase);
            if (vertMatch.Success)
            {
                result.PassportSeriesNumber = $"{vertMatch.Groups[1].Value}{vertMatch.Groups[2].Value} {vertMatch.Groups[3].Value}";
            }
            else
            {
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
            }
        }

        // 3. Issued by (labeled or implicit Russian police/MVD/UFMS lines)
        var issuedBy = Regex.Match(text, @"(?:Паспорт\s+выдан|Кем\s+выдан|Выдан)\s*[:\-]?\s*([^\n]+)", RegexOptions.IgnoreCase);
        if (issuedBy.Success)
        {
            result.PassportIssuedBy = CleanValue(issuedBy.Groups[1].Value);
        }
        else
        {
            var deptLines = text.Split('\n')
                .Select(CleanValue)
                .Where(l => l.Length >= 5 && !l.StartsWith("MRZ:", StringComparison.OrdinalIgnoreCase) &&
                            Regex.IsMatch(l, @"\b(?:ОТДЕЛОМ|ОТДЕЛЕНИЕМ|УФМС|ОУФМС|МВД|ОВД|ГУ\s+МВД|ОКТЯБРЬСКОГО|ВНУТРЕННИХ\s+ДЕЛ|ТП\s+УФМС|ПО\s+РЕСПУБЛИКЕ|ПО\s+ГОР|ОКРУГА|ГОРОДА)\b", RegexOptions.IgnoreCase))
                .Take(3)
                .ToList();
            if (deptLines.Count > 0)
                result.PassportIssuedBy = string.Join(" ", deptLines);
        }

        // 4. Dates (labeled or inferred from plausible chronological order)
        var issueDateMatch = Regex.Match(text, @"Дата\s+выдачи\s*[:\-]?\s*(\d{2}\s*\.\s*\d{2}\s*\.\s*\d{4})", RegexOptions.IgnoreCase);
        if (issueDateMatch.Success && string.IsNullOrWhiteSpace(result.PassportIssueDate))
            result.PassportIssueDate = ConvertRuDateToIso(issueDateMatch.Groups[1].Value);

        var allDates = new List<(string Iso, DateOnly Date)>();
        foreach (Match m in DateWithSpacesRegex().Matches(text))
        {
            var iso = ConvertRuDateToIso(m.Value);
            if (iso != null && DateOnly.TryParse(iso, out var d) && d.Year is >= 1900 and <= 2030)
            {
                if (allDates.All(x => x.Iso != iso))
                    allDates.Add((iso, d));
            }
        }

        if (string.IsNullOrWhiteSpace(result.BirthDate))
        {
            var birthCandidate = allDates
                .Where(x => x.Iso != result.PassportIssueDate && x.Date.Year is >= 1940 and <= 2018)
                .OrderBy(x => x.Date)
                .FirstOrDefault();
            if (birthCandidate.Iso != null)
                result.BirthDate = birthCandidate.Iso;
        }

        if (string.IsNullOrWhiteSpace(result.PassportIssueDate))
        {
            var issueCandidate = allDates
                .Where(x => x.Iso != result.BirthDate && x.Date.Year is >= 1997 and <= 2027)
                .OrderByDescending(x => x.Date)
                .FirstOrDefault();
            if (issueCandidate.Iso != null)
                result.PassportIssueDate = issueCandidate.Iso;
        }

        // 5. Fallback: detect unlabeled Russian uppercase single-word name lines (e.g. passports without MRZ)
        if (string.IsNullOrWhiteSpace(result.LastName) || string.IsNullOrWhiteSpace(result.FirstName))
        {
            ExtractUnlabeledPassportNames(text, result);
        }
    }

    private sealed record MrzParsedData(
        string? LastName = null,
        string? FirstName = null,
        string? MiddleName = null,
        string? BirthDate = null,
        string? Gender = null,
        string? PassportSeriesNumber = null,
        string? PassportIssueDate = null);

    private static MrzParsedData ExtractRussianPassportMrz(string text)
    {
        var rawLines = text.Split('\n')
            .Select(l => Regex.Replace(l.Trim(), @"^MRZ\s*:\s*", "", RegexOptions.IgnoreCase))
            .Select(l => Regex.Replace(l.ToUpperInvariant(), @"\s+", ""))
            .Where(l => l.Length >= 18)
            .ToList();

        string? line1 = rawLines.FirstOrDefault(l =>
            l.StartsWith("PNRUS") || l.StartsWith("PMRUS") ||
            (l.Contains("<<") && l.Contains("RUS") && !Regex.IsMatch(l, @"^\d{6}")));

        string? line2 = rawLines.FirstOrDefault(l =>
            Regex.IsMatch(l, @"^\d{8,12}RU[S5]\d{6}") ||
            (l.Contains("RUS") && Regex.IsMatch(l, @"RU[S5]\d{6}") && !l.StartsWith("PN") && !l.StartsWith("PM")));

        string? last = null, first = null, middle = null;
        if (!string.IsNullOrWhiteSpace(line1))
        {
            var body = Regex.Replace(line1, @"^P[NM]RU[S5]", "");
            body = body.TrimEnd('<');
            var parts = body.Split("<<", 2, StringSplitOptions.None);
            if (parts.Length >= 1 && parts[0].Length >= 2)
                last = NormalizeName(DecodeRussianMrzName(parts[0]));
            if (parts.Length >= 2)
            {
                var given = parts[1].Split('<', StringSplitOptions.RemoveEmptyEntries);
                if (given.Length >= 1 && given[0].Length >= 2)
                    first = NormalizeName(DecodeRussianMrzName(given[0]));
                if (given.Length >= 2 && given[1].Length >= 2)
                    middle = NormalizeName(DecodeRussianMrzName(given[1]));
            }
        }

        string? seriesNum = null, birthDate = null, gender = null, issueDate = null;
        if (!string.IsNullOrWhiteSpace(line2))
        {
            var normalizedL2 = line2.Replace("RU5", "RUS");
            var m = Regex.Match(normalizedL2, @"^(?<doc>\d{9})(?<chk1>\d)?RUS(?<dob>\d{6})(?<chk2>\d)?(?<sex>[MFМЖ])?");
            if (m.Success)
            {
                var doc9 = m.Groups["doc"].Value;
                var dob6 = m.Groups["dob"].Value;
                var sex = m.Groups["sex"].Value;

                // Russian internal passport MRZ line 2 places the 4th series digit right after the filler '<'s
                var tailMatch = Regex.Match(normalizedL2[(m.Index + m.Length)..], @"<+(?<s4>\d)(?<issue>\d{6})");
                if (tailMatch.Success)
                {
                    var series4 = doc9[..3] + tailMatch.Groups["s4"].Value;
                    var num6 = doc9[3..9];
                    seriesNum = $"{series4} {num6}";
                    issueDate = ParseMrzDate(tailMatch.Groups["issue"].Value, isIssueDate: true);
                }

                birthDate = ParseMrzDate(dob6, isIssueDate: false);
                if (sex is "M" or "М") gender = "Male";
                else if (sex is "F" or "Ж") gender = "Female";
            }
            else
            {
                // Partial/noisy MRZ: do NOT override a clean vertical series/number strip!
                var pm = Regex.Match(normalizedL2, @"^(?<full>\d{10})RUS");
                if (pm.Success)
                {
                    var full = pm.Groups["full"].Value;
                    seriesNum = $"{full[..4]} {full[4..10]}";
                }
            }
        }

        return new MrzParsedData(last, first, middle, birthDate, gender, seriesNum, issueDate);
    }

    private static string? ParseMrzDate(string yyMmDd, bool isIssueDate)
    {
        if (yyMmDd.Length != 6 || !yyMmDd.All(char.IsDigit))
            return null;
        var yy = int.Parse(yyMmDd[..2]);
        var mm = int.Parse(yyMmDd[2..4]);
        var dd = int.Parse(yyMmDd[4..6]);
        if (mm is < 1 or > 12 || dd is < 1 or > 31)
            return null;

        var year = isIssueDate
            ? (yy <= 35 ? 2000 + yy : 1900 + yy)
            : (yy <= 18 ? 2000 + yy : 1900 + yy);

        if (DateOnly.TryParseExact($"{year:D4}-{mm:D2}-{dd:D2}", "yyyy-MM-dd", out var d))
            return d.ToString("yyyy-MM-dd");
        return null;
    }

    private static string DecodeRussianMrzName(string token)
    {
        // Clean common OCR mix-ups in MRZ zone (letters only except RF digits 2,3,4,6,7,8,9)
        var s = token.ToUpperInvariant().Replace("0", "O").Replace("1", "I");

        // Handle standard multi-letter transliteration sequences when present (e.g. "ZELENSKAIA")
        s = s.Replace("SHCH", "Щ")
             .Replace("ZH", "Ж")
             .Replace("KH", "Х")
             .Replace("TS", "Ц")
             .Replace("CH", "Ч")
             .Replace("SH", "Ш")
             .Replace("YU", "Ю")
             .Replace("YA", "Я")
             .Replace("IA", "Я");

        // Official RF internal passport MRZ character table (Приказ МВД России)
        var map = new Dictionary<char, char>
        {
            ['A'] = 'А', ['B'] = 'Б', ['V'] = 'В', ['G'] = 'Г', ['D'] = 'Д',
            ['E'] = 'Е', ['2'] = 'Ё', ['Z'] = 'З', ['I'] = 'И', ['Q'] = 'Й',
            ['K'] = 'К', ['L'] = 'Л', ['M'] = 'М', ['N'] = 'Н', ['O'] = 'О',
            ['P'] = 'П', ['R'] = 'Р', ['S'] = 'С', ['T'] = 'Т', ['U'] = 'У',
            ['F'] = 'Ф', ['H'] = 'Х', ['C'] = 'Ц', ['3'] = 'Ч', ['4'] = 'Ш',
            ['6'] = 'Щ', ['9'] = 'Ь', ['Y'] = 'Ы', ['X'] = 'Ъ', ['8'] = 'Э',
            ['7'] = 'Ю', ['J'] = 'Я', ['W'] = 'Ж',
        };

        var chars = new char[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            var ch = s[i];
            chars[i] = map.TryGetValue(ch, out var ru) ? ru : ch;
        }
        return new string(chars);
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
            "ВНУТРЕННИХ", "ДЕЛ", "ОКРУГА", "РАЙОНА", "ГОРОДА", "МВД", "ОВД", "УФМС",
            "ОУФМС", "РОССИИ", "ПО", "ГОР", "ОБЛ", "ОБЛАСТИ", "КРАЙ", "КРАЯ", "РЕСП",
            "РЕСПУБЛИКЕ", "РЕСПУБЛИКИ", "РЕСПУБЛИКА", "МУЖ", "ЖЕН", "ПОЛ", "ДАТА",
            "РОЖДЕНИЯ", "МЕСТО", "КОД", "ПОДРАЗДЕЛЕНИЯ", "ФАМИЛИЯ", "ИМЯ", "ОТЧЕСТВО",
            "СЕРИЯ", "НОМЕР", "СНИЛС", "ВЕРТ", "ЛИЧНЫЙ", "ПОДПИСЬ", "СССР", "УССР",
            "ПОСЕЛКЕ", "ПОСЕЛКА", "СЕЛА", "ДЕРЕВНИ", "УЛИЦА", "ДОМ", "КВАРТИРА", "ОРГАН",
            "УКРАИНСКАЯ", "РОССИЙСКОЙ", "ФЕДЕРАЦИИ"
        };

        var candidates = new List<string>();
        foreach (var rawLine in text.Split('\n'))
        {
            var trimmed = rawLine.Trim();
            if (trimmed.StartsWith("MRZ:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("Серия и номер", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("Код подразделения", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("СНИЛС:", StringComparison.OrdinalIgnoreCase))
                continue;

            // Skip lines that look like a Russian issuing authority or birthplace phrase
            if (Regex.IsMatch(trimmed, @"\b(?:ГОР\.|С\.|П\.|Д\.|ПОС\.|Р-НА|ОБЛ\.|КРАЯ|РЕСП\.|ОКРУГА|РАЙОНА|УФМС|ОУФМС|ОВД|МВД|ОТДЕЛОМ|ОТДЕЛЕНИЕМ|ВНУТРЕННИХ)\b", RegexOptions.IgnoreCase))
                continue;

            // Skip words ending in typical genitive/adjective authority suffixes ("ОКТЯБРЬСКОГО", "АРХАНГЕЛЬСКА", "ВИННИЦКОЙ")
            var cleaned = Regex.Replace(trimmed, @"[^А-ЯЁа-яё\- ]", " ").Trim();
            var tokens = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 3 && !stopWords.Contains(t))
                .ToList();

            if (tokens.Count == 1 && tokens[0].All(c => char.IsUpper(c) || c == '-'))
            {
                var u = tokens[0].ToUpperInvariant();
                if (u.EndsWith("ОГО") || u.EndsWith("ЕГО") || u.EndsWith("СКОЙ") || u.EndsWith("ЦКОЙ") || u.EndsWith("ЬСКА") || u.EndsWith("ОВА"))
                {
                    // Could still be a surname ending in ОВА/ОГО in rare cases, so only skip if clearly authority/place? Actually keep surnames ending in ОВА!
                    if (u.EndsWith("ОГО") || u.EndsWith("ЕГО") || u.EndsWith("СКОЙ") || u.EndsWith("ЦКОЙ") || u.EndsWith("ЬСКА"))
                        continue;
                }
                candidates.Add(NormalizeName(tokens[0]));
            }
        }

        if (candidates.Count >= 3 && string.IsNullOrWhiteSpace(result.LastName) && string.IsNullOrWhiteSpace(result.FirstName))
        {
            result.LastName = candidates[0];
            result.FirstName = candidates[1];
            result.MiddleName = candidates[2];
        }
        else if (candidates.Count >= 2 && string.IsNullOrWhiteSpace(result.LastName))
        {
            var second = candidates[1].ToUpperInvariant();
            if (IsPatronymic(second))
            {
                if (string.IsNullOrWhiteSpace(result.FirstName)) result.FirstName = candidates[0];
                if (string.IsNullOrWhiteSpace(result.MiddleName)) result.MiddleName = candidates[1];
            }
            else
            {
                result.LastName = candidates[0];
                if (string.IsNullOrWhiteSpace(result.FirstName)) result.FirstName = candidates[1];
            }
        }
    }

    private static bool IsPatronymic(string upper) =>
        upper.EndsWith("ОВНА") || upper.EndsWith("ЕВНА") || upper.EndsWith("ИЧНА") ||
        upper.EndsWith("ОВИЧ") || upper.EndsWith("ЕВИЧ") || upper.EndsWith("ИЧ");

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
               lower.Contains("код") || lower.Contains("снилс") || lower.Contains("mrz");
    }

    private static Regex LabeledNameRegex(string label) =>
        new($@"{label}\s*[:\-]?\s*([А-ЯЁA-Z][А-ЯЁа-яёA-Za-z\-]+)", RegexOptions.IgnoreCase);

    [GeneratedRegex(@"\b(\d{3})[-\s]?(\d{3})[-\s]?(\d{3})[-\s]?(\d{2})\b")]
    private static partial Regex SnilsRegex();

    [GeneratedRegex(@"\b(\d{2})\s*(\d{2})\s+(\d{6})\b")]
    private static partial Regex PassportSeriesNumberRegex();

    [GeneratedRegex(@"\b\d{2}\s*\.\s*\d{2}\s*\.\s*\d{4}\b")]
    private static partial Regex DateWithSpacesRegex();
}
