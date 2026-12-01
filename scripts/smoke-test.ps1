param([string]$BaseUrl='http://localhost:5086')
$ErrorActionPreference='Stop'
$info=Invoke-RestMethod "$BaseUrl/api/v1/system/info"
if ($info.name -ne 'Logistics ERP API') { throw 'System info failed' }
$live=Invoke-WebRequest "$BaseUrl/health/live"
if ($live.StatusCode -ne 200) { throw 'Liveness failed' }
$ready=Invoke-WebRequest "$BaseUrl/health/ready" -SkipHttpErrorCheck
$db=Invoke-WebRequest "$BaseUrl/api/v1/system/database-readiness" -SkipHttpErrorCheck
Write-Host "Info PASS; Liveness PASS; SQL readiness HTTP $($ready.StatusCode); Schema readiness HTTP $($db.StatusCode)"
if ($ready.StatusCode -ne 200 -or $db.StatusCode -ne 200) { exit 1 }
