using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Admissions.Application.Common;
using Admissions.Application.DTOs.Ocr;
using Admissions.Application.Interfaces;
using Admissions.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Admissions.Infrastructure.Ocr;

/// <summary>
/// Optional external AI structuring service (OpenAI). Strictly disabled unless configured AND explicitly consented by user.
/// </summary>
public class OpenAiStructuringService : IExternalAiStructuringService
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OpenAiStructuringService> _logger;

    public OpenAiStructuringService(
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<OpenAiStructuringService> logger)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public bool IsConfigured =>
        bool.TryParse(_configuration["OpenAI:Enabled"], out var enabled) && enabled &&
        !string.IsNullOrWhiteSpace(_configuration["OpenAI:ApiKey"]);

    public async Task<RecognizedFieldsDto?> EnrichFieldsAsync(
        string rawText,
        DocumentType documentType,
        RecognizedFieldsDto baseline,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(rawText))
            return null;

        try
        {
            var apiKey = _configuration["OpenAI:ApiKey"]!;
            var baseUrl = (_configuration["OpenAI:BaseUrl"] ?? "https://api.openai.com/v1").TrimEnd('/');
            var model = _configuration["OpenAI:Model"] ?? "gpt-4o-mini";

            var client = _httpClientFactory.CreateClient("OpenAI");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            var payload = new
            {
                model,
                temperature = 0,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new
                    {
                        role = "system",
                        content = "Extract only facts explicitly present in the OCR text of a Russian admission document (passport/certificate/SNILS). Never invent missing values; use null when absent. Output valid JSON matching RecognizedFieldsDto schema."
                    },
                    new
                    {
                        role = "user",
                        content = $"DocumentType: {documentType}\nBaselineJSON: {JsonSerializer.Serialize(baseline, DomainMappers.JsonOptions)}\n\nOCR_TEXT:\n{rawText}"
                    }
                }
            };

            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync($"{baseUrl}/chat/completions", content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("OpenAI API returned status {StatusCode}", response.StatusCode);
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(body);
            var msgContent = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            if (string.IsNullOrWhiteSpace(msgContent))
                return null;

            return JsonSerializer.Deserialize<RecognizedFieldsDto>(msgContent, DomainMappers.JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "External OpenAI enrichment failed; falling back to local parser result.");
            return null;
        }
    }
}
