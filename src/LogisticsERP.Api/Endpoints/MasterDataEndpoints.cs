using System.Security.Claims;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Application.BranchAccess;
namespace LogisticsERP.Api.Endpoints;
public sealed record MasterTokenRequest(string Token);
public static class MasterDataEndpoints
{
    const string Excel="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    static long Company(HttpContext c)=>long.Parse(c.User.FindFirstValue("company_id")!);
    static long Actor(HttpContext c)=>long.Parse(c.User.FindFirstValue("sub")!);
    static bool Scope(MasterDefinition d,BranchAccessContext scope)=>scope.Scope?.AllBranches==true || d.Kind=="warehouses" && scope.BranchId.HasValue;
    static IResult Error(ArgumentException e)=>Results.Problem(statusCode:400,title:e.Message);
    public static void MapMasterData(this WebApplication app)
    {
        foreach(var definition in MasterDefinitions.All)
        {
            var d=definition; var group=app.MapGroup("/api/v1/master-data/"+d.Kind).WithTags("Master data import").RequireAuthorization(d.ReadPermission);
            group.AddEndpointFilter(async(context,next)=>{context.HttpContext.Response.Headers.CacheControl="no-store";return await next(context);});
            // Editing relationships requires access to the referenced master data as well.
            if(d.Fields.Any(f=>f.Type is "branch" or "branches"))group.RequireAuthorization("CORE_BRANCHES_READ");
            if(d.Fields.Any(f=>f.Type=="coverage"))group.RequireAuthorization("CORE_GEOGRAPHY_READ");
            group.MapGet("",async(HttpContext c,BranchAccessContext scope,MasterDataService service,CancellationToken ct)=>Scope(d,scope)?Results.Ok(new{Definition=d,Snapshot=await service.GetAllMasterDataAsync(d.Kind,Company(c),ct)}):Results.Forbid());
            group.MapGet("/template",async(string? search,bool? isActive,bool? empty,HttpContext c,BranchAccessContext scope,MasterDataService service,CancellationToken ct)=>{
                if(!Scope(d,scope))return Results.Forbid();
                try{return Results.File(await service.DownloadTemplateAsync(d.Kind,Company(c),ct,search,isActive,empty??false),Excel,d.Kind+"-template.xlsx");}catch(UnauthorizedAccessException){return Results.Forbid();}catch(ArgumentException e){return Error(e);}
            }).Produces(200,contentType:Excel).RequireAuthorization(d.ManagePermission);
            group.MapPost("/verify",async(HttpContext c,BranchAccessContext scope,MasterDataService service,CancellationToken ct)=>{
                if(!Scope(d,scope))return Results.Forbid();
                try {
                    if(!c.Request.HasFormContentType)return Results.Problem(statusCode:400,title:"اختر ملف Excel.");
                    var form=await c.Request.ReadFormAsync(ct);if(form.Files.Count!=1)return Results.Problem(statusCode:400,title:"ارفع ملفًا واحدًا فقط.");
                    var file=form.Files[0];if(file.Length>8_000_000||!file.FileName.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase))return Results.Problem(statusCode:400,title:"اختر ملف .xlsx بحد أقصى 8 ميجابايت.");
                    using var stream=new MemoryStream();await file.CopyToAsync(stream,ct);
                    return Results.Ok(await service.VerifyWorkbookAsync(d.Kind,Company(c),Actor(c),stream.ToArray(),ct));
                }catch(UnauthorizedAccessException){return Results.Forbid();}catch(ArgumentException e){return Error(e);}catch(InvalidDataException){return Results.Problem(statusCode:400,title:"محتوى الملف غير صالح.");}
            }).RequireAuthorization(d.ManagePermission);
            group.MapPost("/import",async(MasterTokenRequest request,HttpContext c,BranchAccessContext scope,MasterDataService service,CancellationToken ct)=>{
                if(!Scope(d,scope))return Results.Forbid();
                try{return Results.Ok(await service.ImportWorkbookAsync(d.Kind,request.Token,Company(c),Actor(c),ct));}catch(UnauthorizedAccessException){return Results.Forbid();}catch(ArgumentException e){return Error(e);}
            }).RequireAuthorization(d.ManagePermission);
            group.MapPost("/errors",(MasterTokenRequest request,HttpContext c,BranchAccessContext scope,MasterDataService service)=>{
                if(!Scope(d,scope))return Results.Forbid();
                try{return Results.File(service.DownloadErrors(d.Kind,request.Token,Company(c),Actor(c)),Excel,d.Kind+"-not-saved.xlsx");}catch(UnauthorizedAccessException){return Results.Forbid();}catch(ArgumentException e){return Error(e);}
            }).Produces(200,contentType:Excel).RequireAuthorization(d.ManagePermission);
            group.MapPost("/save",async(MasterManualRequest request,HttpContext c,BranchAccessContext scope,MasterDataService service,CancellationToken ct)=>{
                if(!Scope(d,scope))return Results.Forbid();
                try {var result=await service.SaveManualAsync(d.Kind,Company(c),Actor(c),request,ct);return Results.Json(result,statusCode:result.Status=="ERROR"?409:result.Status=="UNKNOWN"?503:200);}catch(UnauthorizedAccessException){return Results.Forbid();}catch(ArgumentException e){return Error(e);}
            }).RequireAuthorization(d.ManagePermission);
        }
    }
}
