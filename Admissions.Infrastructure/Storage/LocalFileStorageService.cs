using Admissions.Application.Common;
using Admissions.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Admissions.Infrastructure.Storage;

public class LocalFileStorageService : IFileStorageService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".png", ".jpg", ".jpeg"
    };

    private readonly string _uploadsRoot;
    private readonly long _maxFileSizeBytes;
    private readonly IAdmissionsDbContext _dbContext;

    public LocalFileStorageService(
        IConfiguration configuration,
        IHostEnvironment environment,
        IAdmissionsDbContext dbContext)
    {
        _dbContext = dbContext;
        var configuredPath = configuration["Storage:UploadsPath"] ?? "uploads";
        _uploadsRoot = Path.IsPathRooted(configuredPath)
            ? Path.GetFullPath(configuredPath)
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuredPath));
        Directory.CreateDirectory(_uploadsRoot);

        _maxFileSizeBytes = long.TryParse(configuration["Storage:MaxFileSizeBytes"], out var maxBytes) && maxBytes > 0
            ? maxBytes
            : 10 * 1024 * 1024;
    }

    public async Task<StoredFileResult> SaveAsync(
        Stream content,
        string originalFileName,
        string contentType,
        long length,
        CancellationToken cancellationToken = default)
    {
        if (length <= 0)
            throw new ApiException(400, "Файл пуст.", "empty_file");

        if (length > _maxFileSizeBytes)
            throw new ApiException(400, $"Размер файла превышает допустимый предел ({_maxFileSizeBytes / (1024 * 1024)} МБ).", "file_too_large");

        var ext = Path.GetExtension(originalFileName ?? string.Empty).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new ApiException(400, "Поддерживаются только файлы формата PDF, PNG, JPG и JPEG.", "unsupported_file_type");

        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, cancellationToken);
        var bytes = ms.ToArray();

        if (bytes.Length == 0 || bytes.Length > _maxFileSizeBytes)
            throw new ApiException(400, "Недопустимый размер загружаемого файла.", "invalid_file_size");

        ValidateMagicBytes(bytes, ext);

        var now = DateTime.UtcNow;
        var subDir = Path.Combine(now.ToString("yyyy"), now.ToString("MM"));
        var targetDir = Path.Combine(_uploadsRoot, subDir);
        Directory.CreateDirectory(targetDir);

        var storedFileName = $"{Guid.NewGuid():N}{ext}";
        var relativePath = Path.Combine(subDir, storedFileName).Replace('\\', '/');
        var absolutePath = ResolveAbsolutePath(relativePath);

        await File.WriteAllBytesAsync(absolutePath, bytes, cancellationToken);

        var normalizedContentType = ext switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            _ => "image/jpeg"
        };

        return new StoredFileResult(storedFileName, relativePath, normalizedContentType, bytes.LongLength);
    }

    public Task<Stream> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveAbsolutePath(relativePath);
        if (!File.Exists(fullPath))
            throw new ApiException(404, "Файл документа не найден на сервере.", "file_not_found");

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult(stream);
    }

    public Task DeleteIfUnreferencedAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var stillReferenced = _dbContext.Documents.Any(d => d.FilePath == relativePath);
        if (stillReferenced) return Task.CompletedTask;

        var fullPath = ResolveAbsolutePath(relativePath);
        if (File.Exists(fullPath))
            File.Delete(fullPath);

        return Task.CompletedTask;
    }

    public string ResolveAbsolutePath(string relativePath)
    {
        var safeRelative = relativePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_uploadsRoot, safeRelative));
        if (!fullPath.StartsWith(_uploadsRoot, StringComparison.OrdinalIgnoreCase))
            throw new ApiException(400, "Недопустимый путь к файлу.", "invalid_file_path");

        return fullPath;
    }

    private static void ValidateMagicBytes(byte[] bytes, string ext)
    {
        if (ext == ".pdf")
        {
            if (bytes.Length < 5 ||
                bytes[0] != 0x25 || bytes[1] != 0x50 || bytes[2] != 0x44 || bytes[3] != 0x46 || bytes[4] != 0x2D)
                throw new ApiException(400, "Содержимое файла не соответствует формату PDF.", "invalid_pdf_signature");
        }
        else if (ext == ".png")
        {
            if (bytes.Length < 8 ||
                bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47)
                throw new ApiException(400, "Содержимое файла не соответствует формату PNG.", "invalid_png_signature");
        }
        else if (ext is ".jpg" or ".jpeg")
        {
            if (bytes.Length < 3 ||
                bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[2] != 0xFF)
                throw new ApiException(400, "Содержимое файла не соответствует формату JPEG.", "invalid_jpeg_signature");
        }
    }
}
