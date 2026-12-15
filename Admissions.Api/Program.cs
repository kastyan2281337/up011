using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using Admissions.Api.Middleware;
using Admissions.Api.Security;
using Admissions.Api.Swagger;
using Admissions.Application.Common;
using Admissions.Application.Interfaces;
using Admissions.Infrastructure;
using Admissions.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MySqlConnector;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Load .env from content root or solution parent directory if present (never overwriting explicit environment variables)
LoadDotEnv(builder.Environment.ContentRootPath);
builder.Configuration.AddEnvironmentVariables();

builder.Host.UseSerilog((ctx, lc) =>
    lc.ReadFrom.Configuration(ctx.Configuration)
      .WriteTo.Console());

builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = ctx =>
        {
            var errors = ctx.ModelState
                .Where(kv => kv.Value?.Errors.Count > 0)
                .ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value!.Errors.Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Некорректное значение" : e.ErrorMessage).ToArray());

            var firstError = errors.Values.SelectMany(v => v).FirstOrDefault() ?? "Ошибка валидации входных данных.";
            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new ApiErrorResponse
            {
                StatusCode = StatusCodes.Status400BadRequest,
                ErrorCode = "validation_error",
                Message = firstError,
                Errors = errors
            });
        };
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key не задан. Настройте .env или appsettings.");
var masterApiToken = builder.Configuration["ApiAuth:MasterToken"]?.Trim();

builder.Services.AddAuthentication("SmartAuth")
    .AddPolicyScheme("SmartAuth", "JWT Bearer или постоянный API-токен", options =>
    {
        options.ForwardDefaultSelector = context =>
        {
            if (context.Request.Headers.TryGetValue(ApiTokenAuthenticationHandler.ApiKeyHeaderName, out var apiKey) &&
                !string.IsNullOrWhiteSpace(apiKey))
            {
                return ApiTokenAuthenticationHandler.SchemeName;
            }

            var rawToken = ApiTokenAuthenticationHandler.ExtractRawToken(context.Request);
            if (!string.IsNullOrWhiteSpace(rawToken))
            {
                if (!string.IsNullOrEmpty(masterApiToken) && string.Equals(rawToken, masterApiToken, StringComparison.Ordinal))
                    return ApiTokenAuthenticationHandler.SchemeName;

                // JWT всегда состоит из 3 сегментов, разделённых точками; неистекающие API-токены имеют формат API-... или мастер-токен.
                if (rawToken.Count(c => c == '.') != 2)
                    return ApiTokenAuthenticationHandler.SchemeName;
            }

            return JwtBearerDefaults.AuthenticationScheme;
        };
    })
    .AddScheme<AuthenticationSchemeOptions, ApiTokenAuthenticationHandler>(ApiTokenAuthenticationHandler.SchemeName, _ => { })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "Admissions.Api",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "Admissions.Client",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new ApiErrorResponse
                {
                    StatusCode = StatusCodes.Status401Unauthorized,
                    ErrorCode = "unauthorized",
                    Message = "Требуется авторизация (передайте корректный Bearer JWT-токен)."
                }, DomainMappers.JsonOptions));
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new ApiErrorResponse
                {
                    StatusCode = StatusCodes.Status403Forbidden,
                    ErrorCode = "forbidden",
                    Message = "Недостаточно прав доступа для выполнения операции."
                }, DomainMappers.JsonOptions));
            }
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Электронная приёмная абитуриентов (СПО) — API",
        Version = "v1",
        Description = "REST API информационной системы приёма абитуриентов в организации среднего профессионального образования (РФ): авторизация JWT, анкета и профиль абитуриента, справочник организаций и специальностей СПО, заявления с приоритетами и конкурсным рейтингом, хранение и проверка документов, OCR (Tesseract + PDF) и панель администрирования."
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT / API Token",
        In = ParameterLocation.Header,
        Description = "Введите 24ч JWT-токен (из /api/auth/login или /api/auth/token) ИЛИ неистекающий API-токен / мастер-токен (Swagger добавит префикс Bearer автоматически)."
    });

    c.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Name = ApiTokenAuthenticationHandler.ApiKeyHeaderName,
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Неистекающий API-токен или мастер-токен из .env в заголовке X-Api-Key."
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        },
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "ApiKey" }
            },
            Array.Empty<string>()
        }
    });

    var apiXml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(apiXml))
        c.IncludeXmlComments(apiXml, includeControllerXmlComments: true);

    var appXml = Path.Combine(AppContext.BaseDirectory, "Admissions.Application.xml");
    if (File.Exists(appXml))
        c.IncludeXmlComments(appXml);

    c.OperationFilter<StandardErrorResponsesOperationFilter>();
});

var app = builder.Build();

// Auto-create database in Open Server MySQL if missing, apply EF Core migrations, and seed demo data
using (var scope = app.Services.CreateScope())
{
    var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Server=127.0.0.1;Port=3306;Database=admissions_db;User=root;Password=;CharSet=utf8mb4;";
    await EnsureMySqlDatabaseExistsAsync(connStr);

    var db = scope.ServiceProvider.GetRequiredService<AdmissionsDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db, hasher);
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

var swaggerEnabled = !bool.TryParse(builder.Configuration["Swagger:Enabled"], out var sw) || sw;
if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Электронная приёмная API v1");
        c.RoutePrefix = "swagger";
        c.DocumentTitle = "Swagger UI — Электронная приёмная абитуриентов";
        c.DisplayRequestDuration();
    });
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api") ||
        context.Request.Path.StartsWithSegments("/swagger"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var indexPath = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html");
    if (File.Exists(indexPath))
    {
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(indexPath);
        return;
    }

    context.Response.Redirect("/swagger");
});

app.Run();

static async Task EnsureMySqlDatabaseExistsAsync(string connectionString)
{
    var csb = new MySqlConnectionStringBuilder(connectionString);
    var dbName = string.IsNullOrWhiteSpace(csb.Database) ? "admissions_db" : csb.Database;
    csb.Database = string.Empty;

    await using var conn = new MySqlConnection(csb.ConnectionString);
    await conn.OpenAsync();
    await using var cmd = conn.CreateCommand();
    var safeDbName = dbName.Replace("`", "``");
    cmd.CommandText = $"CREATE DATABASE IF NOT EXISTS `{safeDbName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
    await cmd.ExecuteNonQueryAsync();
}

static void LoadDotEnv(string contentRoot)
{
    var candidates = new[]
    {
        Path.Combine(contentRoot, ".env"),
        Path.GetFullPath(Path.Combine(contentRoot, "..", ".env"))
    };

    foreach (var envPath in candidates)
    {
        if (!File.Exists(envPath)) continue;
        foreach (var rawLine in File.ReadAllLines(envPath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;
            var idx = line.IndexOf('=');
            if (idx <= 0) continue;
            var key = line[..idx].Trim();
            var value = line[(idx + 1)..].Trim().Trim('"');
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                Environment.SetEnvironmentVariable(key, value);
        }
        break;
    }
}

public partial class Program { }
