using System.Text.Json;
using LogisticsERP.Application.Common;
using Microsoft.AspNetCore.WebUtilities;
namespace LogisticsERP.Api.Middleware;
public sealed class ApiResponseMiddleware(RequestDelegate next) {
 static readonly JsonSerializerOptions JsonOptions=new(JsonSerializerDefaults.Web);
 public async Task InvokeAsync(HttpContext context){
  if(!context.Request.Path.StartsWithSegments("/api/v1")){await next(context);return;}
  var original=context.Response.Body;await using var buffer=new MemoryStream();context.Response.Body=buffer;
  try{
   await next(context);var status=context.Response.StatusCode;
   // HTTP 204/304 and HEAD cannot carry a JSON body. The status message remains available as a header.
   if(status is 204 or 304 || HttpMethods.IsHead(context.Request.Method)){context.Response.Headers["X-Status-Message"]=ReasonPhrases.GetReasonPhrase(status);context.Response.Body=original;return;}
   buffer.Position=0;JsonElement? viewModel=null;string message=ReasonPhrases.GetReasonPhrase(status);
   if(buffer.Length>0){
    if(context.Response.ContentType?.Contains("json",StringComparison.OrdinalIgnoreCase)!=true){context.Response.Body=original;await buffer.CopyToAsync(original,context.RequestAborted);return;}
    using var document=await JsonDocument.ParseAsync(buffer,cancellationToken:context.RequestAborted);viewModel=document.RootElement.Clone();
    if(status>=400&&viewModel.Value.ValueKind==JsonValueKind.Object){foreach(var key in new[]{"title","error"})if(viewModel.Value.TryGetProperty(key,out var text)&&text.ValueKind==JsonValueKind.String){message=text.GetString()??message;break;}}
   }
   var payload=JsonSerializer.SerializeToUtf8Bytes(new ApiResponse<JsonElement?>(viewModel,status,message),JsonOptions);
   context.Response.Body=original;context.Response.ContentType="application/json; charset=utf-8";context.Response.ContentLength=payload.Length;await original.WriteAsync(payload,context.RequestAborted);
  }finally{context.Response.Body=original;}
 }
}

