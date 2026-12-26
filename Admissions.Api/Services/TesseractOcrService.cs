using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Admissions.Application.DTOs.Ocr;
using Admissions.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Admissions.Infrastructure.Ocr;

public class TesseractOcrService : IOcrService
{
    private const string InstallGuide =
        "• Tesseract (встроенный CLI): winget install UB-Mannheim.TesseractOCR (выберите Russian script/language).\n" +
        "• EasyOCR (Python, ru+en): python -m pip install easyocr (или install-ocr-on-d.bat).\n" +
        "• RapidOCR / PaddleOCR (Python, кириллица): python -m pip install rapidocr onnxruntime.";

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
        string engine = "auto",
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
                "В PDF не обнаружен текстовый слой (документ является сканом). Для OCR сканов загрузите страницы как PNG/JPG или введите данные вручную.");
        }

        var normalizedEngine = (engine ?? "auto").Trim().ToLowerInvariant();

        if (normalizedEngine == "hybrid" || normalizedEngine == "paddleocr" || normalizedEngine == "easyocr")
        {
            return await RunPythonOcrAsync(absoluteFilePath, normalizedEngine, cancellationToken);
        }

        if (normalizedEngine == "auto")
        {
            var pyProbe = await ProbePythonOcrAsync(cancellationToken);
            if (pyProbe.HasHybrid)
                return await RunPythonOcrAsync(absoluteFilePath, "hybrid", cancellationToken);
            if (pyProbe.HasEasyOcr)
                return await RunPythonOcrAsync(absoluteFilePath, "easyocr", cancellationToken);
            if (pyProbe.HasPaddle)
                return await RunPythonOcrAsync(absoluteFilePath, "paddleocr", cancellationToken);
        }

        return await RunTesseractAsync(absoluteFilePath, cancellationToken);
    }

    public async Task<OcrHealthDto> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        var executable = ResolveExecutablePath();
        var probe = await ProbeTesseractAsync(executable, cancellationToken);
        var pyProbe = await ProbePythonOcrAsync(cancellationToken);

        return new OcrHealthDto
        {
            TesseractAvailable = probe.Available,
            TesseractVersion = probe.Version,
            RussianLanguagePackAvailable = probe.HasRus,
            EnglishLanguagePackAvailable = probe.HasEng,
            PythonAvailable = pyProbe.PythonAvailable,
            PaddleOcrAvailable = pyProbe.HasPaddle,
            EasyOcrAvailable = pyProbe.HasEasyOcr,
            PdfTextExtractionAvailable = true,
            ExternalOpenAiConfigured = _externalAi.IsConfigured,
            DiagnosticMessage =
                $"Hybrid (PP-OCRv6 + EasyOCR): {(pyProbe.HasHybrid ? "готов (офлайн)" : "не установлен")} | " +
                $"Tesseract: {(probe.Available ? $"{probe.Version} (rus={(probe.HasRus ? "да" : "нет")})" : "нет")} | " +
                $"PaddleOCR: {(pyProbe.HasPaddle ? "готов" : "не установлен")} | " +
                $"EasyOCR: {(pyProbe.HasEasyOcr ? "готов" : "не установлен")}.",
            InstallInstructions = InstallGuide
        };
    }

    private async Task<OcrRawResult> RunTesseractAsync(string absoluteFilePath, CancellationToken cancellationToken)
    {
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
                langWarning = "Tesseract OCR найден, но русский языковой пакет (rus.traineddata) не установлен в папке tessdata — распознавание выполнено на английском (eng). Для кириллицы установите Russian при установке Tesseract или скопируйте rus.traineddata в C:\\Program Files\\Tesseract-OCR\\tessdata\\.";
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
                $"Tesseract OCR завершился с ошибкой ({exitCode}): {stderr.Trim()}.");
        }

        var confidence = await TryEstimateConfidenceAsync(executable, absoluteFilePath, effectiveLangs, tessdataPath, cancellationToken);
        var cleanText = stdout.Trim();
        var warning = langWarning ?? (string.IsNullOrWhiteSpace(cleanText)
            ? "Текст на изображении не обнаружен. Проверьте качество снимка или заполните поля вручную."
            : null);

        return new OcrRawResult(true, cleanText, confidence, "TesseractOCR", warning);
    }

    private async Task<OcrRawResult> RunPythonOcrAsync(
        string absoluteFilePath,
        string engine,
        CancellationToken cancellationToken)
    {
        var pythonExe = await ResolvePythonPathAsync(cancellationToken);
        if (pythonExe == null)
        {
            return new OcrRawResult(
                false,
                string.Empty,
                null,
                "PythonUnavailable",
                "Python 3 не найден на сервере. Установите Python 3 и выполните: pip install easyocr paddleocr paddlepaddle");
        }

        var scriptPath = ResolveRunnerScriptPath();
        if (!File.Exists(scriptPath))
        {
            return new OcrRawResult(false, string.Empty, null, "RunnerMissing", $"Не найден скрипт {scriptPath}.");
        }

        var args = $"\"{scriptPath}\" --engine {engine} --image \"{absoluteFilePath}\"";
        var extraEnv = BuildPythonOcrEnvironment();
        var (code, stdout, stderr) = await RunProcessAsync(pythonExe, args, cancellationToken, extraEnv);

        var lastLine = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim();
        if (!string.IsNullOrWhiteSpace(lastLine) && lastLine.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(lastLine);
                var root = doc.RootElement;
                var ok = root.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                var usedEngine = root.TryGetProperty("engine", out var engProp) ? engProp.GetString() ?? engine : engine;

                if (!ok)
                {
                    var errMsg = root.TryGetProperty("error", out var errProp) ? errProp.GetString() : stderr;
                    return new OcrRawResult(false, string.Empty, null, usedEngine, errMsg);
                }

                var text = root.TryGetProperty("text", out var txtProp) ? txtProp.GetString() ?? string.Empty : string.Empty;
                double? conf = root.TryGetProperty("confidence", out var confProp) && confProp.ValueKind == JsonValueKind.Number
                    ? confProp.GetDouble()
                    : null;

                return new OcrRawResult(
                    true,
                    text.Trim(),
                    conf,
                    usedEngine,
                    string.IsNullOrWhiteSpace(text) ? "Текст на изображении не обнаружен." : null);
            }
            catch
            {
                // fall through to generic error below
            }
        }

        return new OcrRawResult(
            false,
            string.Empty,
            null,
            $"{engine}Error",
            $"Ошибка запуска {engine} (код {code}): {(string.IsNullOrWhiteSpace(stderr) ? stdout : stderr).Trim()}");
    }

    private async Task<(bool PythonAvailable, bool HasHybrid, bool HasPaddle, bool HasEasyOcr)> ProbePythonOcrAsync(CancellationToken cancellationToken)
    {
        var pythonExe = await ResolvePythonPathAsync(cancellationToken);
        if (pythonExe == null)
            return (false, false, false, false);

        var scriptPath = ResolveRunnerScriptPath();
        if (!File.Exists(scriptPath))
            return (true, false, false, false);

        try
        {
            var extraEnv = BuildPythonOcrEnvironment();
            var (code, stdout, _) = await RunProcessAsync(pythonExe, $"\"{scriptPath}\" --check", cancellationToken, extraEnv);
            if (code != 0) return (true, false, false, false);

            var line = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim();
            if (string.IsNullOrWhiteSpace(line)) return (true, false, false, false);

            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            var hasHybrid = root.TryGetProperty("hybrid", out var h) && h.GetBoolean();
            var hasPaddle = root.TryGetProperty("paddle", out var p) && p.GetBoolean();
            var hasEasy = root.TryGetProperty("easyocr", out var e) && e.GetBoolean();
            return (true, hasHybrid, hasPaddle, hasEasy);
        }
        catch
        {
            return (true, false, false, false);
        }
    }

    private static string ResolveRunnerScriptPath()
    {
        var inBaseServices = Path.Combine(AppContext.BaseDirectory, "Services", "ocr_runner.py");
        if (File.Exists(inBaseServices)) return inBaseServices;
        var inBaseOcr = Path.Combine(AppContext.BaseDirectory, "Ocr", "ocr_runner.py");
        if (File.Exists(inBaseOcr)) return inBaseOcr;
        var inCwdServices = Path.Combine(Directory.GetCurrentDirectory(), "Services", "ocr_runner.py");
        if (File.Exists(inCwdServices)) return inCwdServices;
        return Path.Combine(Directory.GetCurrentDirectory(), "Ocr", "ocr_runner.py");
    }

    private Dictionary<string, string>? BuildPythonOcrEnvironment()
    {
        var modelsDir = _configuration["Ocr:ModelsDir"]?.Trim();
        if (string.IsNullOrWhiteSpace(modelsDir) || !Directory.Exists(modelsDir))
        {
            if (Directory.Exists(@"Z:\agdownloads\ocr_models"))
                modelsDir = @"Z:\agdownloads\ocr_models";
            else
            {
                var localModels = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".ocr-env", "models"));
                if (Directory.Exists(Path.GetDirectoryName(localModels)!))
                    modelsDir = localModels;
                else if (Directory.Exists(@"D:\"))
                    modelsDir = @"D:\antigravity\up01\.ocr-env\models";
            }
        }

        if (string.IsNullOrWhiteSpace(modelsDir))
            return null;

        return new Dictionary<string, string>
        {
            ["OCR_MODELS_DIR"] = modelsDir
        };
    }

    private async Task<string?> ResolvePythonPathAsync(CancellationToken cancellationToken)
    {
        var configured = _configuration["Ocr:PythonExecutablePath"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
            return configured;

        var candidates = new[]
        {
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), ".ocr-env", "Scripts", "python.exe")),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".ocr-env", "Scripts", "python.exe")),
            @"D:\antigravity\up01\.ocr-env\Scripts\python.exe",
            "python",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Python\Python312\python.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Python\Python311\python.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Python\Python310\python.exe"),
            @"Z:\python\python.exe"
        };

        foreach (var candidate in candidates)
        {
            try
            {
                if (Path.IsPathRooted(candidate) && !File.Exists(candidate))
                    continue;
                var (code, _, _) = await RunProcessAsync(candidate, "--version", cancellationToken);
                if (code == 0) return candidate;
            }
            catch
            {
                // try next
            }
        }

        return null;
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
        CancellationToken cancellationToken,
        Dictionary<string, string>? extraEnvironment = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        if (extraEnvironment != null)
        {
            foreach (var kv in extraEnvironment)
                psi.Environment[kv.Key] = kv.Value;
        }

        using var process = new Process { StartInfo = psi };

        process.Start();
        var stdOutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stdErrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        return (process.ExitCode, await stdOutTask, await stdErrTask);
    }
}
