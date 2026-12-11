using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EcommerceApi.Data;

/// <summary>
/// Allows `dotnet ef migrations` to target SQLite cleanly at design time.
/// </summary>
public class SqliteDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SqliteApplicationDbContext>
{
    public SqliteApplicationDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var connectionString = configuration.GetConnectionString("SqliteConnection")
            ?? "Data Source=ecommerce_dev.db";

        var optionsBuilder = new DbContextOptionsBuilder<SqliteApplicationDbContext>();
        optionsBuilder.UseSqlite(connectionString);

        return new SqliteApplicationDbContext(optionsBuilder.Options);
    }
}
