using ClosedXML.Excel;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Data.Workbooks;
using Xunit;
namespace LogisticsERP.Tests;
public sealed class MasterBrowserFixtures
{
    [Fact]public void Master_Browser_Fixture_Workbooks_Are_Importable()
    {
        var output=Environment.GetEnvironmentVariable("ERP_MASTER_FIXTURE_ROOT");
        var company=long.TryParse(Environment.GetEnvironmentVariable("ERP_OP_COMPANY"),out var c)?c:1;
        var gov=Environment.GetEnvironmentVariable("ERP_OP_GOV_CODE")??"G";
        var coverage=gov+"/"+gov;
        var writer=new MasterWorkbook();
        foreach(var d in MasterDefinitions.All)
        {
            Dictionary<string,string> Values(string code,string name)
            {var v=d.Fields.ToDictionary(f=>f.Key,f=>f.Key=="isActive"?"true":f.Type=="boolean"?"false":"");v["code"]=code;v["name"]=name;if(v.ContainsKey("branchCode"))v["branchCode"]="UI-B1";if(v.ContainsKey("mobile"))v["mobile"]="01000000123";if(v.ContainsKey("branchCodes"))v["branchCodes"]="UI-B1;UI-B2";if(v.ContainsKey("defaultBranchCode"))v["defaultBranchCode"]="UI-B1";if(v.ContainsKey("coverageCodes"))v["coverageCodes"]=coverage;return v;}
            var snapshot=new MasterSnapshot([], [new("UI-B1","UI-B1 — Branch One",true),new("UI-B2","UI-B2 — Branch Two",true)], [new(coverage,coverage+" — Area",true)]);
            using var wb=new XLWorkbook(new MemoryStream(writer.Template(d,company,snapshot)));var sheet=wb.Worksheet("البيانات");
            var rows=new[]{Values("UI-MANUAL","Updated from Excel"),Values("UI-EXCEL","Created from Excel"),Values("UI-BAD",""),Values("UI-EXCEL","Created from Excel")};
            for(var n=0;n<rows.Length;n++)for(var i=0;i<d.Fields.Length;i++)sheet.Cell(n+2,i+3).Value=rows[n][d.Fields[i].Key];
            using var stream=new MemoryStream();wb.SaveAs(stream);var bytes=stream.ToArray();Assert.Equal(4,writer.Read(d,company,bytes).Length);
            var corrected=writer.Errors(d,company,[new(4,Values("UI-BAD","Corrected from error file"),Error:"الاسم مطلوب")]);Assert.Single(writer.Read(d,company,corrected));
            if(output is not null){Directory.CreateDirectory(output);File.WriteAllBytes(Path.Combine(output,d.Kind+"-import.xlsx"),bytes);File.WriteAllBytes(Path.Combine(output,d.Kind+"-corrected.xlsx"),corrected);}
        }
    }
}
