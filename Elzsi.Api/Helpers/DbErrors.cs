using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Helpers;

public static class DbErrors
{
    /// True when SQL Server refused the save because of a unique index.
    public static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };
}