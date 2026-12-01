using System.Security.Claims;
using LogisticsERP.Application.Assignments;
namespace LogisticsERP.Api.Endpoints;
public static class AssignmentEndpoints {
 public static readonly string[] Permissions=["OPS_ASSIGNMENTS_READ","OPS_ASSIGNMENTS_CREATE","OPS_ASSIGNMENTS_CONFIRM","OPS_ASSIGNMENTS_CANCEL"];
 static long Company(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("company_id")!);
 static long Actor(ClaimsPrincipal p)=>long.Parse(p.FindFirstValue("sub")!);
 static IResult Reply(AssignmentResult r,HttpContext c,long shipment){if(r.Value is null)return Results.Problem(statusCode:r.Status,title:r.Error);if(r.Tag is not null)c.Response.Headers.ETag=r.Tag;return r.Status==201?Results.Created($"/api/v1/shipments/{shipment}/assignments",r.Value):Results.Ok(r.Value);}
 public static void MapAssignments(this WebApplication app){var g=app.MapGroup("/api/v1/shipments").WithTags("Assignments").RequireAuthorization();
  g.MapGet("/{id:long}/assignments",async(long id,ClaimsPrincipal u,IAssignmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.HistoryAssignmentAsync(Company(u),id,ct),c,id)).RequireAuthorization("OPS_ASSIGNMENTS_READ");
  g.MapPatch("/{id:long}/assignment/{assignmentId:long}/cancel",async(long id,long assignmentId,AssignmentCancelRequest req,ClaimsPrincipal u,IAssignmentService service,HttpContext c,CancellationToken ct)=>string.IsNullOrWhiteSpace(req.Reason)?Results.Problem(statusCode:400,title:"Cancellation reason required"):Reply(await service.MutateAssignmentAsync(Company(u),Actor(u),id,assignmentId,null,c.Request.Headers.IfMatch.ToString(),ct,req.Reason),c,id)).RequireAuthorization("OPS_ASSIGNMENTS_CANCEL");
  g.MapPost("/{id:long}/assignment",async(long id,AssignmentRequest req,ClaimsPrincipal u,IAssignmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateAssignmentAsync(Company(u),Actor(u),id,null,req,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("OPS_ASSIGNMENTS_CREATE");
  g.MapPatch("/{id:long}/assignment/{assignmentId:long}/confirm",async(long id,long assignmentId,ClaimsPrincipal u,IAssignmentService service,HttpContext c,CancellationToken ct)=>Reply(await service.MutateAssignmentAsync(Company(u),Actor(u),id,assignmentId,null,c.Request.Headers.IfMatch.ToString(),ct),c,id)).RequireAuthorization("OPS_ASSIGNMENTS_CONFIRM");
 }
}


