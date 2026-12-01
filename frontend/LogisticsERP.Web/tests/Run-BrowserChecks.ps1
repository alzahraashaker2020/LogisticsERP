$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$taskCredential=Import-Clixml (Join-Path $taskRoot '../../tests/local-access/mohamed.khaled.credential.xml')
$taskPrevious=@{}
foreach($key in @('ERP_E2E_USERNAME','ERP_E2E_PASSWORD')){$taskPrevious[$key]=[Environment]::GetEnvironmentVariable($key,'Process')}
try {
 $env:ERP_E2E_USERNAME=$taskCredential.UserName
 $env:ERP_E2E_PASSWORD=$taskCredential.GetNetworkCredential().Password
 Push-Location $taskRoot
 try { & npx playwright test; if($LASTEXITCODE -ne 0){throw 'Browser checks failed.'} } finally {Pop-Location}
} finally {foreach($key in $taskPrevious.Keys){[Environment]::SetEnvironmentVariable($key,$taskPrevious[$key],'Process')}}
