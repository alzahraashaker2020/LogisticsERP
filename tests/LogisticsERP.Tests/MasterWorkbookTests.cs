using ClosedXML.Excel;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Data.Workbooks;
using Microsoft.AspNetCore.DataProtection;
using System.IO.Compression;
using Xunit;
namespace LogisticsERP.Tests;
public sealed class MasterWorkbookTests
{
    [Fact]public void Verification_Tokens_Are_Database_Bound_And_Reject_Tampering()
    {var provider=new EphemeralDataProtectionProvider();var test=new MasterTokenProtector(provider,"Server=local;Database=Test");var work=new MasterTokenProtector(provider,"Server=local;Database=Work");var token=test.Protect(new MasterErrorFile(1,1,"branches",DateTimeOffset.UtcNow.AddHours(1),[]));Assert.Equal(1,test.Unprotect<MasterErrorFile>(token).Company);Assert.Throws<ArgumentException>(()=>work.Unprotect<MasterErrorFile>(token));Assert.Throws<ArgumentException>(()=>test.Unprotect<MasterErrorFile>("forged"));}
    [Fact]public void Error_Download_Token_Cannot_Be_Used_As_An_Import_Plan()
    {var protector=new MasterTokenProtector(new EphemeralDataProtectionProvider(),"Server=local;Database=Test");var file=new MasterErrorFile(1,1,"branches",DateTimeOffset.UtcNow.AddHours(1),[]);var token=protector.Protect(file);var decoded=protector.Unprotect<MasterErrorFile>(token);Assert.Equal(file.Company,decoded.Company);Assert.Equal(file.Kind,decoded.Kind);Assert.Empty(decoded.Rows);Assert.Throws<ArgumentException>(()=>protector.Unprotect<MasterPlan>(token));}
    static readonly MasterSnapshot Empty=new([], [new("001","001 — فرع",true)], [new("G/A","G/A — منطقة",true)]);
    static byte[] Change(byte[] bytes,Action<XLWorkbook> edit){using var wb=new XLWorkbook(new MemoryStream(bytes));edit(wb);using var output=new MemoryStream();wb.SaveAs(output);return output.ToArray();}
    [Theory][InlineData("branches")][InlineData("warehouses")][InlineData("merchants")][InlineData("couriers")][InlineData("agents")]
    public void Every_Master_Template_RoundTrips_And_Has_Required_Lookups(string kind)
    {
        var writer=new MasterWorkbook();var d=MasterDefinitions.Get(kind);var bytes=writer.Template(d,1,Empty);
        using(var wb=new XLWorkbook(new MemoryStream(bytes))){Assert.True(wb.Worksheet("البيانات").RightToLeft);Assert.Equal(XLWorksheetVisibility.VeryHidden,wb.Worksheet("_schema").Visibility);Assert.NotEmpty(wb.Worksheet("البيانات").DataValidations);}
        var data=Change(bytes,wb=>{var sheet=wb.Worksheet("البيانات");sheet.Cell(2,3).Value="001";sheet.Cell(2,4).Value="اسم";});
        var input=Assert.Single(writer.Read(d,1,data));Assert.Equal("001",input.Values["code"]);Assert.Null(input.Error);
        Assert.Throws<ArgumentException>(()=>writer.Read(d,2,data));
        Assert.Throws<ArgumentException>(()=>writer.Read(MasterDefinitions.Get(kind=="branches"?"warehouses":"branches"),1,data));
    }
    [Fact]public void Formula_And_Numeric_Codes_Are_Row_Errors_Not_Whole_File_Failures()
    {
        var d=MasterDefinitions.Get("branches");var writer=new MasterWorkbook();var bytes=writer.Template(d,1,Empty);
        var data=Change(bytes,wb=>{var sheet=wb.Worksheet("البيانات");sheet.Cell(2,3).Value=1;sheet.Cell(2,4).Value="Name";sheet.Cell(3,3).Value="002";sheet.Cell(3,4).FormulaA1="1+1";sheet.Cell(4,3).Value="003";sheet.Cell(4,4).Value="Name";});
        var rows=writer.Read(d,1,data);Assert.Equal(3,rows.Length);Assert.NotNull(rows[0].Error);Assert.NotNull(rows[1].Error);Assert.Null(rows[2].Error);
    }
    [Fact]public void Unsupported_Formulas_Are_Not_Evaluated_And_Invalid_Metadata_Is_Preserved_In_Error_File()
    {
        var d=MasterDefinitions.Get("branches");var writer=new MasterWorkbook();var bytes=Change(writer.Template(d,1,Empty),wb=>{
            var sheet=wb.Worksheet("البيانات");sheet.Cell(2,3).Value="001";sheet.Cell(2,4).FormulaA1="WEBSERVICE(\"https://example.com\")";
            sheet.Cell(3,1).FormulaA1="WEBSERVICE(\"https://example.com\")";sheet.Cell(3,3).Value="002";sheet.Cell(3,4).Value="Name";
            sheet.Cell(4,3).Value="003";sheet.Cell(4,4).Value="Good";
        });
        var rows=writer.Read(d,1,bytes);Assert.Equal(3,rows.Length);Assert.NotNull(rows[0].Error);Assert.NotNull(rows[1].Error);Assert.Null(rows[2].Error);
        using var errors=new XLWorkbook(new MemoryStream(writer.Errors(d,1,rows.Take(2).ToArray())));
        Assert.False(errors.Worksheet("البيانات").Cell(3,1).HasFormula);Assert.StartsWith("=WEBSERVICE",errors.Worksheet("البيانات").Cell(3,1).GetString());
    }
    [Fact]public void Error_File_Contains_Only_Failures_And_Can_Be_Corrected_And_Reuploaded()
    {
        var d=MasterDefinitions.Get("branches");var writer=new MasterWorkbook();var bytes=writer.Errors(d,1,[new(47,new(){["code"]="001",["name"]="",["address"]="=literal"},Error:"الاسم مطلوب")]);
        using(var wb=new XLWorkbook(new MemoryStream(bytes))){var data=wb.Worksheet("البيانات");Assert.Equal(2,data.LastRowUsed(XLCellsUsedOptions.Contents)!.RowNumber());Assert.Equal(47,data.Cell(2,d.Fields.Length+3).GetValue<int>());Assert.False(data.Cell(2,5).HasFormula);}
        var fixedFile=Change(bytes,wb=>wb.Worksheet("البيانات").Cell(2,4).Value="تم التصحيح");var row=Assert.Single(writer.Read(d,1,fixedFile));Assert.Null(row.Error);Assert.Equal("001",row.Values["code"]);Assert.Equal("تم التصحيح",row.Values["name"]);
    }
    [Fact]public void Invalid_Headers_And_Too_Many_Rows_Are_Rejected()
    {
        var d=MasterDefinitions.Get("branches");var w=new MasterWorkbook();var bytes=w.Template(d,1,Empty);
        Assert.Throws<ArgumentException>(()=>w.Read(d,1,Change(bytes,wb=>wb.Worksheet("البيانات").Cell(1,3).Value="Unknown")));
        Assert.Throws<ArgumentException>(()=>w.Read(d,1,Change(bytes,wb=>wb.Worksheet("البيانات").Cell(2002,3).Value="Extra")));
        Assert.Throws<ArgumentException>(()=>w.Read(d,1,[1,2,3]));
    }
    [Theory][InlineData("external")][InlineData("dtd")][InlineData("cells")]
    public void Package_Is_Checked_Before_Loading_Unsafe_Relationships_Xml_Or_Excessive_Cells(string mode)
    {
        var d=MasterDefinitions.Get("branches");var writer=new MasterWorkbook();var original=writer.Template(d,1,Empty);using var stream=new MemoryStream();stream.Write(original);
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Update,true))
        {
            var entry=zip.CreateEntry(mode=="external"?"custom.rels":"custom.xml");using var output=new StreamWriter(entry.Open());
            output.Write(mode switch{"external"=>"<Relationships><Relationship TargetMode='External' Target='https://example.com'/></Relationships>","dtd"=>"<!DOCTYPE x [<!ENTITY entity 'bad'>]><x>&entity;</x>",_=>"<x>"+string.Concat(Enumerable.Repeat("<c/>",200001))+"</x>"});
        }
        Assert.Throws<ArgumentException>(()=>writer.Read(d,1,stream.ToArray()));
    }
}
