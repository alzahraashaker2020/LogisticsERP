using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace LogisticsERP.Api.Endpoints;

public sealed class CoreConcurrencyOperationFilter:IOperationFilter
{
    public void Apply(OpenApiOperation operation,OperationFilterContext context)
    {
        var path=context.ApiDescription.RelativePath?.TrimEnd('/' );
        if (path?.StartsWith("api/v1/my/",StringComparison.Ordinal)==true || path?.StartsWith("api/v1/party-access/",StringComparison.Ordinal)==true) { if(context.ApiDescription.HttpMethod!="PATCH" && !(context.ApiDescription.HttpMethod=="POST" && path.StartsWith("api/v1/my/shipments/",StringComparison.Ordinal))) return; } else if((path?.StartsWith("api/v1/core/",StringComparison.Ordinal)!=true&&path?.StartsWith("api/v1/parties/",StringComparison.Ordinal)!=true&&path?.StartsWith("api/v1/pricing/",StringComparison.Ordinal)!=true&&path?.StartsWith("api/v1/shipments",StringComparison.Ordinal)!=true&&path?.StartsWith("api/v1/cash-handovers",StringComparison.Ordinal)!=true&&path?.StartsWith("api/v1/finance/",StringComparison.Ordinal)!=true)||(context.ApiDescription.HttpMethod is not ("PUT" or "PATCH")&&!(context.ApiDescription.HttpMethod=="POST"&&path?.StartsWith("api/v1/shipments/",StringComparison.Ordinal)==true&&(path.EndsWith("/assignment",StringComparison.Ordinal)||path.EndsWith("/delivery-attempts",StringComparison.Ordinal)||path.EndsWith("/collections",StringComparison.Ordinal)||path.EndsWith("/returns",StringComparison.Ordinal)||path.EndsWith("/shipping-fees",StringComparison.Ordinal)||path.EndsWith("/post-delivery-returns",StringComparison.Ordinal)))))return;
        operation.Parameters??=new List<OpenApiParameter>();
        operation.Parameters.Add(new(){Name="If-Match",In=ParameterLocation.Header,Required=true,Description="Copy the quoted ETag from the current GET detail response. A stale value returns 412; a missing value returns 428.",Schema=new(){Type="string"}});
    }
}












