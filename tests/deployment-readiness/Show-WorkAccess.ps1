param([switch]$ShowPassword)
$ErrorActionPreference='Stop'
$path=Join-Path (Split-Path $PSScriptRoot -Parent) 'local-access/mohamed.khaled.credential.xml'
if(!(Test-Path -LiteralPath $path)){throw 'Local credential not found on this Windows account.'}
$credential=Import-Clixml -LiteralPath $path
Write-Host 'Company ID: 1'
Write-Host ('Username: '+$credential.UserName)
if($ShowPassword){Write-Host ('Initial password: '+$credential.GetNetworkCredential().Password)}
else{Write-Host 'Run this script with -ShowPassword to display the initial password locally.'}
Write-Host 'Change the initial password after your first login. This saved credential is not updated automatically.'
