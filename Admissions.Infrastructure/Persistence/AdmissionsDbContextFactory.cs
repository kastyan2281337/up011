using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Admissions.Infrastructure.Persistence;

public class AdmissionsDbContextFactory : IDesignTimeDbContextFactory<AdmissionsDbContext>
{
    public AdmissionsDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                   ?? "Host=localhost;Port=5432;Database=admissions_db;Username=postgres;Password=postgres";

        var optionsBuilder = new DbContextOptionsBuilder<AdmissionsDbContext>();
        optionsBuilder.UseNpgsql(conn, b => b.MigrationsAssembly(typeof(AdmissionsDbContext).Assembly.FullName));
        return new AdmissionsDbContext(optionsBuilder.Options);
    }
}
