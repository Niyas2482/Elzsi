
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Elzsi.Api.Helpers;

public static class DbErrors
{
    /// <summary>
    /// Returns true when PostgreSQL rejects a save because
    /// of a unique constraint or unique index violation.
    /// </summary>
    public static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
}
