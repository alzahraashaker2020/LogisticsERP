using ClosedXML.Excel;
using LogisticsERP.Application.Core;
using LogisticsERP.Data.Workbooks;
using Xunit;
namespace LogisticsERP.Tests;

public sealed class GeographyExportTests
{
    [Fact]
    public void Workbook_Preserves_Codes_As_Text_And_Does_Not_Execute_Formula_Like_Names()
    {
        using var stream = new MemoryStream(new GeographyWorkbookWriter().Write(true, [new(3, "001", "=HYPERLINK(\"https://example.com\")", "منطقة", false, 2)]));
        using var wb = new XLWorkbook(stream);
        var sheet = wb.Worksheet("المناطق");
        Assert.Equal("001", sheet.Cell(2, 2).GetString());
        Assert.Equal(XLDataType.Text, sheet.Cell(2, 2).DataType);
        Assert.False(sheet.Cell(2, 3).HasFormula);
        Assert.Equal("لا", sheet.Cell(2, 5).GetString());
        Assert.Equal(2, sheet.Cell(2, 6).GetValue<int>());
        Assert.True(sheet.Protection.IsProtected);
        Assert.True(sheet.RightToLeft);
        Assert.Equal(2, wb.Worksheets.Count);
    }
    [Fact]
    public async Task Export_Includes_All_Pages_And_Preserves_Filter_Scope()
    {
        var reader = new FakeReader();
        var data = await new GeographyExportService(reader, new GeographyWorkbookWriter()).DownloadAsync(true, "001", false, 5, default);
        Assert.Equal([1, 2], reader.Calls.Select(x => x.Page).ToArray());
        Assert.All(reader.Calls, x => { Assert.Equal("001", x.Search); Assert.False(x.IsActive); Assert.Equal(100, x.PageSize); });
        using var wb = new XLWorkbook(new MemoryStream(data));
        Assert.Equal(102, wb.Worksheet("المناطق").LastRowUsed()!.RowNumber());
        Assert.Equal("00101", wb.Worksheet("المناطق").Cell(102, 2).GetString());
    }
    [Fact]
    public async Task Invalid_Export_Filter_Is_Rejected_Before_Reading_Data()
    {
        var reader = new FakeReader(); var service = new GeographyExportService(reader, new GeographyWorkbookWriter());
        await Assert.ThrowsAsync<ArgumentException>(() => service.DownloadAsync(true, null, null, 0, default));
        Assert.Empty(reader.Calls);
    }
    sealed class FakeReader : ICoreReadService
    {
        public List<CoreListFilter> Calls = [];
        public Task<PageResult<AreaInfo>> GetAllAreasAsync(int? governorateId, CoreListFilter f, CancellationToken ct)
        {
            Assert.Equal(5, governorateId); Calls.Add(f);
            var start = (f.Page - 1) * 100 + 1; var take = f.Page == 1 ? 100 : 1;
            return Task.FromResult(new PageResult<AreaInfo>(Enumerable.Range(start, take).Select(i => new AreaInfo(i, 5, i.ToString("D5"), "Area", "منطقة", false)).ToArray(), 101, f.Page, f.PageSize));
        }
        public Task<IReadOnlyList<CompanyInfo>> GetAllCompaniesAsync(long c, CancellationToken ct) => throw new NotSupportedException();
        public Task<CompanyInfo?> GetCompanyAsync(long c, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<BranchInfo>> GetAllBranchesAsync(long c, CoreListFilter f, CancellationToken ct) => throw new NotSupportedException();
        public Task<BranchInfo?> GetBranchAsync(long c, long id, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<WarehouseInfo>> GetAllWarehousesAsync(long c, long? id, CoreListFilter f, CancellationToken ct) => throw new NotSupportedException();
        public Task<WarehouseInfo?> GetWarehouseAsync(long c, long id, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<GovernorateInfo>> GetAllGovernoratesAsync(CoreListFilter f, CancellationToken ct) => throw new NotSupportedException();
    }
}
