param([switch]$CopyPassword,[switch]$ShowPassword)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$path=Join-Path $root 'tests/local-access/platform.admin.credential.xml'
if(!(Test-Path -LiteralPath $path)){throw 'Platform access file is not present for this Windows account.'}
$credential=Import-Clixml -LiteralPath $path
Write-Output ('Platform username: '+$credential.UserName)
if($CopyPassword){Set-Clipboard -Value $credential.GetNetworkCredential().Password;Write-Output 'Platform password copied to clipboard.'}
if($ShowPassword){Write-Output $credential.GetNetworkCredential().Password}
