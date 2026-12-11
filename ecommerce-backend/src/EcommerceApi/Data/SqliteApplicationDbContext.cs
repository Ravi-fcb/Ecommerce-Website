using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Data;

public class SqliteApplicationDbContext : ApplicationDbContext
{
    public SqliteApplicationDbContext(DbContextOptions<SqliteApplicationDbContext> options)
        : base(options)
    {
    }
}
