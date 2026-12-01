using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using LogisticsERP.Application.OperationsReporting;
using Microsoft.Data.SqlClient;

namespace LogisticsERP.Data.Database;

public sealed class SqlOperationsReportingRepository(string connectionString, LogisticsERP.Application.BranchAccess.BranchAccessContext? branchScope = null) : IOperationsReportingRepository
{
    public async Task<OperationsReportResult> GetOperationsReportingAsync(long company, string report, OperationsReportQuery query, CancellationToken ct, bool export = false)
    {
        if (query.MinWaitingHours is < 0 or > 87600 ||
            query.WaitingStage is not (null or "RECEIPT" or "RECEIPT_EXCEPTION" or "SORTING" or "ASSIGNMENT" or "HANDOVER" or "DISPATCH" or "DELIVERY_ATTEMPT" or "RETURN_REVIEW" or "RETURN_START" or "RETURN_TRANSPORT" or "MERCHANT_HANDOVER") ||
            report != "waiting" && (query.WaitingStage is not null || query.MinWaitingHours is not null || query.OverdueOnly is not null))
            return new(400, Error: "Invalid waiting report filters");
        if (export && (query.Page != 1 || query.PageSize != 25))
            return new(400, Error: "Exports include all matching rows; omit paging");
        if (query.Page is < 1 or > 1000000 || query.PageSize is < 1 or > 100 ||
            query.BranchId is <= 0 || query.MerchantId is <= 0 || query.GovernorateId is <= 0 ||
            query.AreaId is <= 0 || query.HolderId is <= 0 || query.Status is { Length: > 40 } ||
            query.HolderType is not (null or "WAREHOUSE" or "COURIER" or "AGENT") ||
            query.HolderId is not null && query.HolderType is null ||
            query.ReturnKind is not (null or "PRE_DELIVERY" or "POST_DELIVERY") ||
            query.ReturnKind is not null && report != "returns")
            return new(400, Error: "Invalid report filters or paging");

        var allCustody = report is "custody" or "waiting" && query.From is null && query.To is null;
        var end = query.To ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = query.From ?? (end.DayNumber >= 29 ? end.AddDays(-29) : DateOnly.MinValue);
        if (start > end || end.Year == 9999 || !allCustody && end.DayNumber - start.DayNumber > 365)
            return new(400, Error: "Use an ordered date range of at most 366 days");

        try
        {
            await using var dataContext = LogisticsErpDbContext.Create(connectionString); var c = (SqlConnection)dataContext.Database.GetDbConnection();
            await BranchSqlContext.Open(c,ct,branchScope);
            await using var q = new SqlCommand("ops.usp_ApiOperationsReport", c)
            { CommandType = CommandType.StoredProcedure, CommandTimeout = 60 };
            void Add(string name, SqlDbType type, object? value, int size = 0)
            {
                var p = size == 0 ? q.Parameters.Add(name, type) : q.Parameters.Add(name, type, size);
                p.Value = value ?? DBNull.Value;
            }
            Add("@CompanyID", SqlDbType.BigInt, company);
            Add("@Report", SqlDbType.NVarChar, report, 20);
            Add("@From", SqlDbType.Date, allCustody ? null : start.ToDateTime(TimeOnly.MinValue));
            Add("@To", SqlDbType.Date, allCustody ? null : end.ToDateTime(TimeOnly.MinValue));
            Add("@BranchID", SqlDbType.BigInt, query.BranchId);
            Add("@MerchantID", SqlDbType.BigInt, query.MerchantId);
            Add("@GovernorateID", SqlDbType.Int, query.GovernorateId);
            Add("@AreaID", SqlDbType.Int, query.AreaId);
            Add("@Status", SqlDbType.NVarChar, query.Status, 40);
            Add("@HolderType", SqlDbType.NVarChar, query.HolderType, 20);
            Add("@HolderID", SqlDbType.BigInt, query.HolderId);
            Add("@ReturnKind", SqlDbType.NVarChar, query.ReturnKind, 20);
            Add("@Page", SqlDbType.Int, query.Page);
            Add("@PageSize", SqlDbType.Int, query.PageSize);
            Add("@Export", SqlDbType.Bit, export);
            Add("@WaitingStage", SqlDbType.NVarChar, query.WaitingStage, 30);
            Add("@MinWaitingHours", SqlDbType.Int, query.MinWaitingHours);
            Add("@OverdueOnly", SqlDbType.Bit, query.OverdueOnly);
            await using var r = await q.ExecuteReaderAsync(ct);
            return await r.ReadAsync(ct)
                ? new(200, JsonSerializer.Deserialize<JsonElement>(r.GetString(0)))
                : new(404, Error: "Report scope not found");
        }
        catch (SqlException e) when (e.Number is 60700 or 60701 or 60702)
        {
            return new(e.Number == 60700 ? 404 : e.Number == 60702 ? 413 : 400, Error: e.Message);
        }
    }
}

