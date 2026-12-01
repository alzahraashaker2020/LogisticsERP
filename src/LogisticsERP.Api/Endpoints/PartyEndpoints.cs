using System.Security.Claims;
using LogisticsERP.Application.Core;
using LogisticsERP.Application.Parties;

namespace LogisticsERP.Api.Endpoints;

public static class PartyEndpoints
{
    public static readonly string[] Permissions=["PARTY_MERCHANTS_READ","PARTY_MERCHANTS_MANAGE","PARTY_COURIERS_READ","PARTY_COURIERS_MANAGE","PARTY_AGENTS_READ","PARTY_AGENTS_MANAGE"];
    static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
    static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
    static IResult Invalid(string title)=>Results.Problem(statusCode:400,title:title);
    static IResult Reply(PartyResult r,HttpContext ctx,string route)
    {
        if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error??"Request failed");
        if(r.Version is not null)ctx.Response.Headers.ETag=r.Version;
        return r.Status==201?Results.Created($"/api/v1/parties/{route}/{((PartyInfo)r.Value).Id}",r.Value):Results.Ok(r.Value);
    }
    public static void MapParties(this WebApplication app)
    {
        foreach(var entry in new[]{(PartyKind.Merchant,"merchants","MERCHANTS"),(PartyKind.Courier,"couriers","COURIERS"),(PartyKind.Agent,"agents","AGENTS")})
        {
            var kind=entry.Item1;var route=entry.Item2;var read="PARTY_"+entry.Item3+"_READ";var manage="PARTY_"+entry.Item3+"_MANAGE";
            var group=app.MapGroup("/api/v1/parties/"+route).WithTags("Parties: "+route).RequireAuthorization();
            group.MapGet("",async([AsParameters] CoreListQuery query,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>query.IsValid()?Reply(await service.GetAllPartiesAsync(kind,Company(user),query.ToFilter(),ct),ctx,route):Invalid("Invalid list filters")).RequireAuthorization(read);
            group.MapGet("/{id:long}",async(long id,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.GetPartyAsync(kind,Company(user),id,ct),ctx,route)).RequireAuthorization(read);
            group.MapPost("",async(PartyRequest req,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.SavePartyAsync(kind,Company(user),Actor(user),null,req,null,null,ct),ctx,route)).RequireAuthorization(manage);
            group.MapPut("/{id:long}",async(long id,PartyRequest req,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.SavePartyAsync(kind,Company(user),Actor(user),id,req,null,ctx.Request.Headers.IfMatch.ToString(),ct),ctx,route)).RequireAuthorization(manage);
            group.MapPatch("/{id:long}/active",async(long id,ActiveRequest req,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>req.IsActive is null?Invalid("isActive is required"):Reply(await service.SavePartyAsync(kind,Company(user),Actor(user),id,null,req.IsActive,ctx.Request.Headers.IfMatch.ToString(),ct),ctx,route)).RequireAuthorization(manage);
            if(kind!=PartyKind.Courier)
            {
                group.MapGet("/{id:long}/branches",async(long id,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.ManagePartyBranchesAsync(kind,Company(user),Actor(user),id,null,null,ct),ctx,route)).RequireAuthorization(read);
                group.MapPut("/{id:long}/branches",async(long id,PartyBranchesRequest req,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>req.Items is null?Invalid("items is required"):Reply(await service.ManagePartyBranchesAsync(kind,Company(user),Actor(user),id,req.Items,ctx.Request.Headers.IfMatch.ToString(),ct),ctx,route)).RequireAuthorization(manage);
            }
            if(kind!=PartyKind.Merchant)
            {
                group.MapGet("/{id:long}/coverage",async(long id,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>Reply(await service.ManagePartyCoverageAsync(kind,Company(user),Actor(user),id,null,null,ct),ctx,route)).RequireAuthorization(read);
                group.MapPut("/{id:long}/coverage",async(long id,PartyCoverageRequest req,ClaimsPrincipal user,IPartyService service,HttpContext ctx,CancellationToken ct)=>req.Items is null?Invalid("items is required"):Reply(await service.ManagePartyCoverageAsync(kind,Company(user),Actor(user),id,req.Items,ctx.Request.Headers.IfMatch.ToString(),ct),ctx,route)).RequireAuthorization(manage);
            }
        }
    }
}

