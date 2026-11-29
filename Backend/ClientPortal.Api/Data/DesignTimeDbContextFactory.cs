using ClientPortal.Api.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClientPortal.Api.Data;

/// <summary>
/// Used only by `dotnet ef` to create migrations and SQL scripts. Reads the same MYSQL_* variables;
/// falls back to placeholders because generating a migration does not connect to a database.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var options = new DatabaseOptions
        {
            Host = Environment.GetEnvironmentVariable("MYSQL_HOST") ?? "localhost",
            Database = Environment.GetEnvironmentVariable("MYSQL_DATABASE") ?? "design_time",
            User = Environment.GetEnvironmentVariable("MYSQL_USER") ?? "design_time",
            Password = Environment.GetEnvironmentVariable("MYSQL_PASSWORD") ?? "",
        };
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySQL(options.BuildConnectionString()).Options);
    }
}
