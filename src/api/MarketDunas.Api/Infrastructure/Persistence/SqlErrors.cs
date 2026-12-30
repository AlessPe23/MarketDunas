using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Infrastructure.Persistence;

public static class SqlErrors
{
    /// <summary>Verdadero si SQL Server rechazó un valor repetido en la restricción indicada.</summary>
    public static bool IsDuplicate(this DbUpdateException exception, string constraint) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 } sql && sql.Message.Contains(constraint, StringComparison.Ordinal);
}
