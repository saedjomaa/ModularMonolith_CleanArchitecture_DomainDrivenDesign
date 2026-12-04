using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CourseHub.BuildingBlocks.Infrastructure.Persistence;

public static class SqlErrors
{
    /// <summary>True when the save failed on a unique index or primary key (SQL Server errors 2601 / 2627).</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
