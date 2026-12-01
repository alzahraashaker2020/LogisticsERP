using Microsoft.EntityFrameworkCore;
using System.Data;
using LogisticsERP.Application.Abstractions;
using LogisticsERP.Application.Database;
using Microsoft.Data.SqlClient;
namespace LogisticsERP.Data.Database;
public sealed class SqlServerDatabaseProbe(string connectionString) : IDatabaseProbe
{
    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        await using var dataContext = LogisticsErpDbContext.Create(connectionString); var conn = (SqlConnection)dataContext.Database.GetDbConnection();
        try
        {
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new SqlCommand("SELECT 1", conn) { CommandTimeout = 5 };
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken)) == 1;
        }
        catch (SqlException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    public async Task<DatabaseReadiness> CheckReadinessAsync(CancellationToken cancellationToken)
    {
        await using var dataContext = LogisticsErpDbContext.Create(connectionString); var conn = (SqlConnection)dataContext.Database.GetDbConnection();
        await conn.OpenAsync(cancellationToken);
        await using var nameCmd = new SqlCommand("SELECT DB_NAME()", conn) { CommandTimeout = 5 };
        var database = Convert.ToString(await nameCmd.ExecuteScalarAsync(cancellationToken)) ?? "";
        var missing = new List<string>();
        foreach (var item in RequiredDatabaseObjects.All)
        {
            const string sql = "SELECT COUNT_BIG(*) FROM sys.objects o INNER JOIN sys.schemas s ON s.schema_id=o.schema_id WHERE s.name=@schema AND o.name=@name AND o.type=@type";
            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 5 };
            cmd.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = item.Schema;
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = item.Name;
            cmd.Parameters.Add("@type", SqlDbType.Char, 2).Value = item.Type;
            if (Convert.ToInt64(await cmd.ExecuteScalarAsync(cancellationToken)) != 1)
                missing.Add(item.QualifiedName);
        }
        return new DatabaseReadiness(true, database, missing);
    }
}

