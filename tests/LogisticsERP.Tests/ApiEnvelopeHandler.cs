using System.Net.Http;
using System.Text;
using System.Text.Json;
using Xunit;
namespace LogisticsERP.Tests;
// Every existing end-to-end assertion also checks the new wire contract before reading its view model.
public sealed class ApiEnvelopeHandler:DelegatingHandler {
 public ApiEnvelopeHandler():base(new HttpClientHandler()){}
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){
  var response=await base.SendAsync(request,ct);
  if(request.RequestUri?.AbsolutePath.StartsWith("/api/v1/")==true&&response.Content.Headers.ContentType?.MediaType?.Contains("json")==true){
   var raw=await response.Content.ReadAsStringAsync(ct);using var doc=JsonDocument.Parse(raw);var frame=doc.RootElement;
   Assert.Equal((int)response.StatusCode,frame.GetProperty("statusCode").GetInt32());Assert.False(string.IsNullOrWhiteSpace(frame.GetProperty("statusMessage").GetString()));
   var model=frame.GetProperty("viewModel");response.Content=new StringContent(model.GetRawText(),Encoding.UTF8,"application/json");
  }
  return response;
 }
}
