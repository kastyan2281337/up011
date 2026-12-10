using Admissions.Application.Interfaces;
using Admissions.Infrastructure.Ocr;
using Admissions.Infrastructure.Persistence;
using Admissions.Infrastructure.Security;
using Admissions.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Admissions.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddDbContext<AdmissionsDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AdmissionsDbContext).Assembly.FullName)));

        services.AddScoped<IAdmissionsDbContext>(sp => sp.GetRequiredService<AdmissionsDbContext>());
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddHttpClient("OpenAI");
        services.AddScoped<IExternalAiStructuringService, OpenAiStructuringService>();
        services.AddScoped<IOcrService, TesseractOcrService>();
        services.AddScoped<IDocumentFieldExtractor, RussianDocumentFieldExtractor>();

        return services;
    }
}
