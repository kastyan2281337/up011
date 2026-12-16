using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Admissions.Infrastructure.Persistence;

public class AdmissionsDbContextFactory : IDesignTimeDbContextFactory<AdmissionsDbContext>
{
    public AdmissionsDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                   ?? "Server=127.0.0.1;Port=3306;Database=admissions_db;User=root;Password=;CharSet=utf8mb4;";

        var optionsBuilder = new DbContextOptionsBuilder<AdmissionsDbContext>();
        var serverVersion = new MySqlServerVersion(new Version(8, 0, 30));
        optionsBuilder.UseMySql(conn, serverVersion, b => b.MigrationsAssembly(typeof(AdmissionsDbContext).Assembly.FullName));
        return new AdmissionsDbContext(optionsBuilder.Options);
    }
}
