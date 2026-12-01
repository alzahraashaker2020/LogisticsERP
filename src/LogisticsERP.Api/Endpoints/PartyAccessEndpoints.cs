using System.Security.Claims;
using LogisticsERP.Application.Collections;
using LogisticsERP.Application.Delivery;
using LogisticsERP.Application.PartyAccess;
using LogisticsERP.Application.ShippingFees;
namespace LogisticsERP.Api.Endpoints;
public static class PartyAccessEndpoints {
 public static readonly string[] Permissions=["AUTH_USER_PARTY_MANAGE"];
 static long Company(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal u)=>long.Parse(u.FindFirstValue("sub")!);
 static IResult Reply(PartyAccessResult r,HttpContext c){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;if(r.Replayed)c.Response.Headers["Idempotency-Replayed"]="true";return r.Status==201?Results.Json(r.Value,statusCode:201):Results.Ok(r.Value);}
 public static void MapPartyAccess(this WebApplication app){var admin=app.MapGroup("/api/v1/party-access/users").WithTags("Party account binding").RequireAuthorization("AUTH_USER_PARTY_MANAGE");
 admin.MapGet("/{id:long}",async(long id,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.AdminPartyAccessAsync(Company(u),Actor(u),id,null,null,null,ct),c));
 admin.MapPost("/{id:long}",async(long id,PartyBindingRequest req,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.AdminPartyAccessAsync(Company(u),Actor(u),id,req,null,null,ct),c));
 admin.MapPatch("/{id:long}/active",async(long id,PartyBindingActiveRequest req,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.AdminPartyAccessAsync(Company(u),Actor(u),id,null,req.IsActive,c.Request.Headers.IfMatch.ToString(),ct),c));
 var portal=app.MapGroup("/api/v1/my").WithTags("My shipments and custody").RequireAuthorization();portal.AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});
 foreach(var(kind,path,permission) in new[]{("profile","/profile",""),("shipments","/shipments","OPS_SHIPMENTS_READ"),("custody","/custody","OPS_SHIPMENTS_READ"),("handovers","/cash-handovers","OPS_CASH_HANDOVERS_READ")}){var resource=kind;var e=portal.MapGet(path,async(ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct,int page=1,int pageSize=25)=>Reply(await service.GetPartyAccessAsync(Company(u),Actor(u),resource,null,page,pageSize,ct),c));if(permission!="")e.RequireAuthorization(permission);}
 portal.MapGet("/shipments/{id:long}",async(long id,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetPartyAccessAsync(Company(u),Actor(u),"shipments",id,1,25,ct),c)).RequireAuthorization("OPS_SHIPMENTS_READ");
 portal.MapGet("/cash-handovers/{id:long}",async(long id,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.GetPartyAccessAsync(Company(u),Actor(u),"handovers",id,1,25,ct),c)).RequireAuthorization("OPS_CASH_HANDOVERS_READ");
 foreach(var(action,path,permission) in new[]{("CONFIRM","/shipments/{id:long}/assignment/{entityId:long}/confirm","OPS_ASSIGNMENTS_CONFIRM"),("DISPATCH","/shipments/{id:long}/out-for-delivery","OPS_DELIVERY_DISPATCH"),("SUBMIT","/cash-handovers/{id:long}/submit","OPS_CASH_HANDOVERS_SUBMIT")}){var op=action;portal.MapPatch(path,async(long id,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePartyAccessAsync(Company(u),Actor(u),op,id,op=="CONFIRM"?new{assignmentId=long.Parse(c.Request.RouteValues["entityId"]!.ToString()!)}:null,c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization(permission);}
 portal.MapPatch("/shipments/{id:long}/post-delivery-returns/{returnId:long}/pickup",async(long id,long returnId,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePartyAccessAsync(Company(u),Actor(u),"PICKUP",id,new{returnId},c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization("OPS_POST_RETURNS_PICKUP");
 portal.MapPost("/shipments/{id:long}/delivery-attempts",async(long id,DeliveryAttemptRequest req,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePartyAccessAsync(Company(u),Actor(u),"ATTEMPT",id,req,c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization("OPS_DELIVERY_ATTEMPTS_CREATE");
 portal.MapPost("/shipments/{id:long}/collections",async(long id,CollectionRequest req,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePartyAccessAsync(Company(u),Actor(u),"COLLECT",id,req,c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization("OPS_COLLECTIONS_CREATE");
 portal.MapPost("/shipments/{id:long}/shipping-fees",async(long id,ShippingFeeRequest req,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePartyAccessAsync(Company(u),Actor(u),"FEE",id,req,c.Request.Headers.IfMatch.ToString(),ct),c)).RequireAuthorization("OPS_SHIPPING_FEES_COLLECT");
 portal.MapPost("/cash-handovers",async(MyHandoverRequest req,ClaimsPrincipal u,IPartyAccessService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutatePartyAccessAsync(Company(u),Actor(u),"HANDOVER_CREATE",0,req,null,ct),c)).RequireAuthorization("OPS_CASH_HANDOVERS_CREATE");
 }
}


