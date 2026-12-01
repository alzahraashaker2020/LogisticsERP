using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
namespace LogisticsERP.Api.Endpoints;
public sealed class ApiResponseOperationFilter:IOperationFilter {
 public void Apply(OpenApiOperation operation,OperationFilterContext context){
  foreach(var entry in operation.Responses){
   if(entry.Key is "204" or "304"){entry.Value.Headers["X-Status-Message"]=new(){Description="HTTP status message for responses without a body",Schema=new(){Type="string"}};continue;}
   if(entry.Value.Content.Keys.Any(k=>!k.Contains("json",StringComparison.OrdinalIgnoreCase)))continue;
   var schema=entry.Value.Content.Values.FirstOrDefault()?.Schema??new OpenApiSchema{Type="object"};
   entry.Value.Content.Clear();entry.Value.Content["application/json"]=new(){Schema=new(){Type="object",Required=new HashSet<string>{"viewModel","statusCode","statusMessage"},Properties=new Dictionary<string,OpenApiSchema>{{"viewModel",schema},{"statusCode",new(){Type="integer",Format="int32",Description="Matches the HTTP status"}},{"statusMessage",new(){Type="string"}}}}};
  }
 }
}
