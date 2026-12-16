using Admissions.Application.DTOs.Ocr;
using Admissions.Domain.Entities;
using Admissions.Domain.Enums;

namespace Admissions.Application.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
    bool IsHashed(string storedValue);
}

public interface IJwtTokenGenerator
{
    (string Token, DateTime ExpiresAt) GenerateToken(User user, string displayName);
}

public interface IEmailSender
{
    bool IsSmtpConfigured { get; }
    Task<bool> SendTwoFactorCodeAsync(string toEmail, string displayName, string code, CancellationToken cancellationToken = default);
}

public record StoredFileResult(string StoredFileName, string RelativePath, string ContentType, long FileSizeBytes);

public interface IFileStorageService
{
    Task<StoredFileResult> SaveAsync(Stream content, string originalFileName, string contentType, long length, CancellationToken cancellationToken = default);
    Task<Stream> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default);
    Task DeleteIfUnreferencedAsync(string relativePath, CancellationToken cancellationToken = default);
    string ResolveAbsolutePath(string relativePath);
}

public record OcrRawResult(bool Success, string ExtractedText, double? Confidence, string EngineUsed, string? WarningMessage);

public interface IOcrService
{
    Task<OcrRawResult> ExtractTextAsync(string absoluteFilePath, string contentType, string engine = "auto", CancellationToken cancellationToken = default);
    Task<OcrHealthDto> CheckHealthAsync(CancellationToken cancellationToken = default);
}

public interface IDocumentFieldExtractor
{
    RecognizedFieldsDto ExtractFields(string rawText, DocumentType documentType);
}

public interface IExternalAiStructuringService
{
    bool IsConfigured { get; }
    Task<RecognizedFieldsDto?> EnrichFieldsAsync(string rawText, DocumentType documentType, RecognizedFieldsDto baseline, CancellationToken cancellationToken = default);
}
