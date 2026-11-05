using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Data;

public sealed class PostgresAppDbContext : AppDbContext
{
    public PostgresAppDbContext(
        DbContextOptions<PostgresAppDbContext> options)
        : base(options)
    {
    }
}