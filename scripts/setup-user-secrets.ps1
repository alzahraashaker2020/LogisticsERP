$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../src/LogisticsERP.Api/LogisticsERP.Api.csproj'
dotnet user-secrets init --project $project
Write-Host 'Enter your SQL connection string (e.g. Server=localhost;Database=LogisticsERP_Test;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;)'
$cs = Read-Host 'Connection string'
if ([string]::IsNullOrWhiteSpace($cs)) { throw 'Connection string required' }
dotnet user-secrets set 'ConnectionStrings:LogisticsERP' $cs --project $project
Write-Host 'Saved to .NET user-secrets (outside repository). Do not commit credentials.'
