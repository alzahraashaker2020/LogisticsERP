using Microsoft.EntityFrameworkCore;
using System.Data;
using LogisticsERP.Application.BranchAccess;
using Microsoft.Data.SqlClient;

namespace LogisticsERP.Data.Database;

public static class BranchSqlContext
{
    public static async Task Open(SqlConnection connection, CancellationToken ct, BranchAccessContext? context = null)
    {
        await connection.OpenAsync(ct);
        // Always replace the pooled connection's context, including for an
        // unrestricted supervisor, so a previous borrower's scope cannot leak.
        await using var command = new SqlCommand("EXEC sys.sp_set_session_context @key=N'ApiBranchID',@value=@branch", connection);
        command.Parameters.Add("@branch", SqlDbType.BigInt).Value = (object?)context?.BranchId ?? DBNull.Value;
        await command.ExecuteNonQueryAsync(ct);
    }
}

