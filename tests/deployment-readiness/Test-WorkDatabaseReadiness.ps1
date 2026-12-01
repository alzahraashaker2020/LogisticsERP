param(
    [string]$Server = '.\MAXSYSTEM',
    [string]$Database = 'LogisticsERP_Test',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'work-database-readiness')
)
$ErrorActionPreference = 'Stop'
if ($Database -notin @('LogisticsERP_Test','LogisticsERP_AuthIntegration')) { throw 'Only named local ERP databases are supported.' }
$taskSql = @"
SET NOCOUNT ON;
IF DB_NAME()<>N'$Database' THROW 60992,'Unexpected database.',1;
SELECT s.name,o.name,RTRIM(o.type)
FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
WHERE o.is_ms_shipped=0 ORDER BY s.name,o.name;
"@
$taskLines = & sqlcmd -S $Server -E -C -b -l 5 -d $Database -h -1 -W -s '|' -Q $taskSql
if ($LASTEXITCODE -ne 0) { throw 'Read-only database inspection failed.' }
$taskPresent = @{}
foreach ($taskLine in $taskLines) {
    if ($taskLine -notmatch '\|') { continue }
    $taskParts = $taskLine -split '\|'
    $taskPresent[$taskParts[0].Trim()+'.'+$taskParts[1].Trim()] = $taskParts[2].Trim()
}
$taskProjectRoot = 'D:\Projects\Logistics\Final Doc for logistics ERP\LogisticsERP_Backend_Phase2_NET10_Complete'
$taskSteps = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'work-database-upgrade-order.json') -Raw | ConvertFrom-Json
$taskRows = foreach ($taskStep in $taskSteps) {
    $taskPath = Join-Path (Join-Path $taskProjectRoot 'database') $taskStep
    $taskText = [IO.File]::ReadAllText($taskPath)
    foreach ($taskMatch in [regex]::Matches($taskText,'(?i)CREATE\s+(?:OR\s+ALTER\s+)?(PROCEDURE|PROC|VIEW|FUNCTION|TABLE|SECURITY\s+POLICY)\s+\[?(\w+)\]?\.\[?(\w+)\]?')) {
        $taskObject = $taskMatch.Groups[2].Value+'.'+$taskMatch.Groups[3].Value
        $taskType = switch -Regex ($taskMatch.Groups[1].Value) {'^PROC' {'P'} '^VIEW' {'V'} '^FUNCTION' {'IF'} '^TABLE' {'U'} '^SECURITY' {'SP'}}
        [pscustomobject]@{ Migration=$taskStep; Object=$taskObject; ExpectedType=$taskType; Present=$taskPresent.ContainsKey($taskObject); ActualType=$taskPresent[$taskObject] }
    }
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$taskRows | Export-Csv -LiteralPath (Join-Path $OutputDirectory 'objects.csv') -NoTypeInformation -Encoding utf8
$taskMissing = @($taskRows | Where-Object { -not $_.Present } | Sort-Object Object -Unique)
$taskSummary = [pscustomobject]@{
    Database=$Database; Server=$Server; CheckedAtUtc=[DateTime]::UtcNow.ToString('o')
    CheckedObjects=@($taskRows | Sort-Object Object -Unique).Count
    MissingObjects=$taskMissing.Count; ObjectPresenceComplete=($taskMissing.Count -eq 0)
    InspectionOnly=$true; DataModified=$false
    Limitation='Presence only: does not verify column definitions, procedure versions, permissions, existing data compatibility, or backup/restore readiness.'
}
$taskSummary | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'summary.json') -Encoding utf8
$taskMissing | Select-Object Migration,Object | Export-Csv -LiteralPath (Join-Path $OutputDirectory 'missing-objects.csv') -NoTypeInformation -Encoding utf8
$taskSummary | Format-List
