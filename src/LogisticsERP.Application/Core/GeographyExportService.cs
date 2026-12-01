namespace LogisticsERP.Application.Core;

public sealed record GeographyExportRow(int Id, string Code, string NameEn, string? NameAr, bool IsActive, int? GovernorateId = null);
public interface IGeographyWorkbookWriter
{
    byte[] Write(bool areas, IReadOnlyList<GeographyExportRow> rows);
}
public sealed class GeographyExportService(ICoreReadService reader, IGeographyWorkbookWriter writer)
{
    public async Task<byte[]> DownloadAsync(bool areas, string? search, bool? isActive, int? governorateId, CancellationToken ct)
    {
        if (search?.Length > 200 || governorateId is <= 0) throw new ArgumentException("Invalid geography filters.");
        var rows = new List<GeographyExportRow>();
        for (var page = 1; ; page++)
        {
            ct.ThrowIfCancellationRequested();
            var filter = new CoreListFilter(page, 100, search, isActive);
            long count;
            if (areas)
            {
                var result = await reader.GetAllAreasAsync(governorateId, filter, ct);
                rows.AddRange(result.Items.Select(x => new GeographyExportRow(x.AreaId, x.Code, x.NameEn, x.NameAr, x.IsActive, x.GovernorateId)));
                count = result.TotalCount;
                if (result.Items.Count == 0) break;
            }
            else
            {
                var result = await reader.GetAllGovernoratesAsync(filter, ct);
                rows.AddRange(result.Items.Select(x => new GeographyExportRow(x.GovernorateId, x.Code, x.NameEn, x.NameAr, x.IsActive)));
                count = result.TotalCount;
                if (result.Items.Count == 0) break;
            }
            if (rows.Count > 100_000) throw new InvalidOperationException("Use narrower filters for this export.");
            if ((long)page * 100 >= count) break;
        }
        return writer.Write(areas, rows);
    }
}
