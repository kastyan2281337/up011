using Admissions.Api.Repositories;
using Admissions.Api.Services;
using Admissions.Application.Interfaces;
using Admissions.Infrastructure.Ocr;
using Admissions.Infrastructure.Persistence;
using Admissions.Infrastructure.Security;
using Admissions.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Admissions.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Server=127.0.0.1;Port=3306;Database=admissions_db;User=root;Password=;CharSet=utf8mb4;";

        var serverVersion = ResolveServerVersion(connectionString);

        services.AddDbContext<AdmissionsDbContext>(options =>
            options.UseMySql(connectionString, serverVersion, mysql =>
                mysql.MigrationsAssembly(typeof(AdmissionsDbContext).Assembly.FullName)));

        services.AddScoped<IAdmissionsDbContext>(sp => sp.GetRequiredService<AdmissionsDbContext>());
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddHttpClient("OpenAI");
        services.AddScoped<IExternalAiStructuringService, OpenAiStructuringService>();
        services.AddScoped<IOcrService, TesseractOcrService>();
        services.AddScoped<IDocumentFieldExtractor, RussianDocumentFieldExtractor>();
        services.AddScoped<GroupEnrollmentService>();

        return services;
    }

    public static ServerVersion ResolveServerVersion(string connectionString)
    {
        try
        {
            var csb = new MySqlConnectionStringBuilder(connectionString)
            {
                Database = string.Empty
            };
            return ServerVersion.AutoDetect(csb.ConnectionString);
        }
        catch
        {
            return new MySqlServerVersion(new Version(8, 0, 30));
        }
    }
}
