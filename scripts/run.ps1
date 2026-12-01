$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
 dotnet restore LogisticsERP.sln
 dotnet build LogisticsERP.sln --no-restore
 dotnet test LogisticsERP.sln --no-build
 dotnet run --project src/LogisticsERP.Api/LogisticsERP.Api.csproj --launch-profile http
} finally { Pop-Location }
