using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using LogisticsERP.Application.BranchAccess;
using Microsoft.Data.SqlClient;

namespace LogisticsERP.Data.Database;

public sealed class SqlBranchAccessRepository(string connectionString) : IBranchAccessRepository
{
    public async Task<BranchAccessScope?> ScopeBranchAccessAsync(long company, long user, CancellationToken ct)
    {
        await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection(); await BranchSqlContext.Open(c, ct);
        await using var q = new SqlCommand("sec.usp_ApiUserBranchScope", c) { CommandType = CommandType.StoredProcedure };
        q.Parameters.Add("@CompanyID", SqlDbType.BigInt).Value = company;
        q.Parameters.Add("@UserID", SqlDbType.BigInt).Value = user;
        await using var r = await q.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? new(r.IsDBNull(0) ? null : r.GetInt64(0), r.GetBoolean(1), r.GetBoolean(2), r.GetBoolean(3), r.GetBoolean(4), r.IsDBNull(5) ? null : Convert.ToHexString((byte[])r[5])) : null;
    }
    public async Task<BranchAccessResult> AdminBranchAccessAsync(long company, long actor, long user, long? branch, bool? active, string? tag, CancellationToken ct)
    {
        if (user <= 0 || branch is <= 0) return new(400, Error: "Invalid user or branch");
        if (active is not null || branch is not null && tag is not null)
        {
            if (string.IsNullOrWhiteSpace(tag)) return new(428, Error: "Binding If-Match required");
            if (!System.Text.RegularExpressions.Regex.IsMatch(tag, "^\"[0-9a-fA-F]{16}\"$")) return new(400, Error: "Invalid binding ETag");
        }
        try
        {
            await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection(); await BranchSqlContext.Open(c, ct);
            await using var q = new SqlCommand("sec.usp_ApiUserBranchAdmin", c) { CommandType = CommandType.StoredProcedure };
            q.Parameters.Add("@CompanyID", SqlDbType.BigInt).Value = company;
            q.Parameters.Add("@ActorID", SqlDbType.BigInt).Value = actor;
            q.Parameters.Add("@UserID", SqlDbType.BigInt).Value = user;
            q.Parameters.Add("@BranchID", SqlDbType.BigInt).Value = (object?)branch ?? DBNull.Value;
            q.Parameters.Add("@IsActive", SqlDbType.Bit).Value = (object?)active ?? DBNull.Value;
            q.Parameters.Add("@ExpectedVersion", SqlDbType.Binary, 8).Value = tag is null ? DBNull.Value : Convert.FromHexString(tag[1..^1]);
            await using var r = await q.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct)) return new(404, Error: "User not found");
            return new(200, JsonSerializer.Deserialize<JsonElement>(r.GetString(0)), Tag: r.IsDBNull(1) ? null : "\"" + Convert.ToHexString((byte[])r[1]) + "\"");
        }
        catch (SqlException e) when (e.Number is >=60900 and <=60905)
        { return new((e.Number % 10) switch { 0 => 404, 1 => 400, 3 => 412, 4 => 403, 5 => 428, _ => 409 }, Error: e.Message); }
    }
}

