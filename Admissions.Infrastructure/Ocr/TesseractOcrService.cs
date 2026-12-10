using System.Diagnostics;
using System.Globalization;
using System.Text;
using Admissions.Application.DTOs.Ocr;
using Admissions.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Admissions.Infrastructure.Ocr;

public class TesseractOcrService : IOcrService
{
    private const string InstallGuide =
        "Для распознавания изображений (PNG/JPG) установите Tesseract OCR с языковыми пакетами rus и eng:\n" +
        "• Windows: winget install UB-Mannheim.TesseractOCR (при установке отметьте Russian script/language), затем добавьте C:\\Program Files\\Tesseract-OCR в PATH или укажите путь в Ocr:TesseractExecutablePath в .env.\n" +
        "• Ubuntu/Debian: sudo apt-get update && sudo apt-get install -y tesseract-ocr tesseract-ocr-rus tesseract-ocr-eng\n" +
        "• Docker: включено автоматически в Admissions.Api/Dockerfile.";

    private readonly IConfiguration _configuration;
    private readonly IExternalAiStructuringService _externalAi;

    public TesseractOcrService(IConfiguration configuration, IExternalAiStructuringService externalAi)
    {
        _configuration = configuration;
        _externalAi = externalAi;
    }

    public async Task<OcrRawResult> ExtractTextAsync(
        string absoluteFilePath,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(absoluteFilePath))
            return new OcrRawResult(false, string.Empty, null, "MissingFile", "Файл не найден на диске.");

        if (contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) ||
            absoluteFilePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            var pdfText = PdfTextExtractor.ExtractText(absoluteFilePath);
            if (pdfText.Count(ch => !char.IsWhiteSpace(ch)) >= 20)
            {
                return new OcrRawResult(true, pdfText, 0.96, "PdfTextExtractor", null);
            }

            return new OcrRawResult(
                false,
                pdfText,
                null,
                "PdfImageLayerUnsupportedWithoutPoppler",
                "В PDF не обнаружен текстовый слой (документ является сканом). Для OCR сканов загрузите страницы как PNG/JPG при установленном Tesseract OCR или введите данные вручную.");
        }

        var executable = ResolveExecutablePath();
        var probe = await ProbeTesseractAsync(executable, cancellationToken);
        if (!probe.Available)
        {
            return new OcrRawResult(
                false,
                string.Empty,
                null,
                "TesseractUnavailable",
                $"Tesseract OCR не установлен или недоступен на сервере. Вы можете заполнить поля анкеты вручную.\n{InstallGuide}");
        }

        var configuredLangs = _configuration["Ocr:Languages"] ?? "rus";
        string effectiveLangs = configuredLangs;
        string? langWarning = null;
        if (configuredLangs.Contains("rus", StringComparison.OrdinalIgnoreCase) && !probe.HasRus)
        {
            if (probe.HasEng)
            {
                effectiveLangs = "eng";
                langWarning = "Tesseract OCR найден, но русский языковой пакет (rus.traineddata) не установлен в папке tessdata — распознавание выполнено на английском (eng). Для распознавания кириллицы установите русский пакет при установке Tesseract или скопируйте rus.traineddata в C:\\Program Files\\Tesseract-OCR\\tessdata\\.";
            }
            else
            {
                return new OcrRawResult(
                    false,
                    string.Empty,
                    null,
                    "TesseractMissingLanguages",
                    "Tesseract OCR найден, но в папке tessdata отсутствуют языковые пакеты rus и eng.");
            }
        }

        var tessdataPath = ResolveTessdataPath();

        var args = new List<string>
        {
            $"\"{absoluteFilePath}\"",
            "stdout",
            "-l", effectiveLangs,
            "--psm", "3",
            "--dpi", "300"
        };

        if (!string.IsNullOrWhiteSpace(tessdataPath))
        {
            args.Add("--tessdata-dir");
            args.Add($"\"{tessdataPath}\"");
        }

        var (exitCode, stdout, stderr) = await RunProcessAsync(executable, string.Join(" ", args), cancellationToken);
        if (exitCode != 0)
        {
            return new OcrRawResult(
                false,
                string.Empty,
                null,
                "TesseractError",
                $"Tesseract OCR завершился с ошибкой ({exitCode}): {stderr.Trim()}. Проверьте наличие языкового пакета rus.traineddata.");
        }

        var confidence = await TryEstimateConfidenceAsync(executable, absoluteFilePath, effectiveLangs, tessdataPath, cancellationToken);
        var cleanText = stdout.Trim();
        var warning = langWarning ?? (string.IsNullOrWhiteSpace(cleanText)
            ? "Текст на изображении не обнаружен. Проверьте качество снимка или заполните поля вручную."
            : null);

        return new OcrRawResult(
            true,
            cleanText,
            confidence,
            "TesseractOCR",
            warning);
    }

    public async Task<OcrHealthDto> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        var executable = ResolveExecutablePath();
        var probe = await ProbeTesseractAsync(executable, cancellationToken);

        return new OcrHealthDto
        {
            TesseractAvailable = probe.Available,
            TesseractVersion = probe.Version,
            RussianLanguagePackAvailable = probe.HasRus,
            EnglishLanguagePackAvailable = probe.HasEng,
            PdfTextExtractionAvailable = true,
            ExternalOpenAiConfigured = _externalAi.IsConfigured,
            DiagnosticMessage = probe.Available
                ? $"Tesseract доступен ({probe.Version}). Языки: rus={(probe.HasRus ? "да" : "нет")}, eng={(probe.HasEng ? "да" : "нет")}."
                : "Tesseract OCR не обнаружен в системе. Извлечение текста из цифровых PDF работает, а для изображений требуется установка Tesseract.",
            InstallInstructions = InstallGuide
        };
    }

    private string ResolveExecutablePath()
    {
        var configured = _configuration["Ocr:TesseractExecutablePath"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (File.Exists(configured))
                return configured;

            if (Directory.Exists(configured))
            {
                var exeInDir = Path.Combine(configured, "tesseract.exe");
                if (File.Exists(exeInDir))
                    return exeInDir;
            }
        }

        var candidates = new[]
        {
            @"C:\Program Files\Tesseract-OCR\tesseract.exe",
            @"C:\Program Files (x86)\Tesseract-OCR\tesseract.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Tesseract-OCR\tesseract.exe")
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return string.IsNullOrWhiteSpace(configured) ? "tesseract" : configured;
    }

    private string? ResolveTessdataPath()
    {
        var configured = _configuration["Ocr:TessdataPath"]?.Trim();
        return !string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured)
            ? configured
            : null;
    }

    private async Task<(bool Available, string? Version, bool HasRus, bool HasEng)> ProbeTesseractAsync(
        string executable,
        CancellationToken cancellationToken)
    {
        try
        {
            var (code, stdout, stderr) = await RunProcessAsync(executable, "--version", cancellationToken);
            if (code != 0)
                return (false, null, false, false);

            var versionLine = (stdout + "\n" + stderr)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()?.Trim();

            var tessdataPath = ResolveTessdataPath();
            var tessdataArg = !string.IsNullOrWhiteSpace(tessdataPath)
                ? $"--list-langs --tessdata-dir \"{tessdataPath}\""
                : "--list-langs";

            var (langCode, langOut, langErr) = await RunProcessAsync(executable, tessdataArg, cancellationToken);
            var combined = (langOut + "\n" + langErr).ToLowerInvariant();
            var hasRus = langCode == 0 && combined.Contains("rus");
            var hasEng = langCode == 0 && combined.Contains("eng");

            return (true, versionLine, hasRus, hasEng);
        }
        catch
        {
            return (false, null, false, false);
        }
    }

    private static async Task<double?> TryEstimateConfidenceAsync(
        string executable,
        string filePath,
        string langs,
        string? tessdataPath,
        CancellationToken cancellationToken)
    {
        try
        {
            var extra = !string.IsNullOrWhiteSpace(tessdataPath) ? $" --tessdata-dir \"{tessdataPath}\"" : string.Empty;
            var (code, tsv, _) = await RunProcessAsync(executable, $"\"{filePath}\" stdout -l {langs} --psm 3{extra} tsv", cancellationToken);
            if (code != 0 || string.IsNullOrWhiteSpace(tsv)) return null;

            var confs = new List<double>();
            foreach (var line in tsv.Split('\n').Skip(1))
            {
                var cols = line.Split('\t');
                if (cols.Length >= 12 &&
                    double.TryParse(cols[10], NumberStyles.Any, CultureInfo.InvariantCulture, out var conf) &&
                    conf >= 0 &&
                    !string.IsNullOrWhiteSpace(cols[11]))
                {
                    confs.Add(conf);
                }
            }

            return confs.Count > 0 ? Math.Round(confs.Average() / 100.0, 2) : null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunProcessAsync(
        string fileName,
        string arguments,
        CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var stdOutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stdErrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        return (process.ExitCode, await stdOutTask, await stdErrTask);
    }
}
