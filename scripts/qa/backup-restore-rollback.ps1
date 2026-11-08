[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$SqlServer = 'localhost',
    [string]$Database = 'OrderPro',
    [string]$BackupFile = "$env:TEMP\orderpro-$([DateTime]::UtcNow.ToString('yyyyMMddHHmmss')).bak",
    [string]$RollbackHealthUrl = $(if ($env:ORDERPRO_API_BASE_URL) { "$($env:ORDERPRO_API_BASE_URL.TrimEnd('/'))/health" } else { 'http://localhost:5000/health' }),
    [switch]$AllowDatabaseMutation
)

$ErrorActionPreference = 'Stop'
if (-not $AllowDatabaseMutation) {
    throw 'Backup/restore mutates the selected database. Re-run only against a disposable QA database with -AllowDatabaseMutation.'
}

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { throw 'sqlcmd is required.' }
if ($PSCmdlet.ShouldProcess($Database, 'Backup database')) {
    sqlcmd -S $SqlServer -Q "BACKUP DATABASE [$Database] TO DISK = N'$BackupFile' WITH INIT, CHECKSUM, STATS=5" | Out-Host
}
if (-not (Test-Path -LiteralPath $BackupFile)) { throw "Backup file was not created: $BackupFile" }

if ($PSCmdlet.ShouldProcess($Database, 'Verify backup')) {
    sqlcmd -S $SqlServer -Q "RESTORE VERIFYONLY FROM DISK = N'$BackupFile' WITH CHECKSUM" | Out-Host
}

try {
    $health = Invoke-WebRequest -UseBasicParsing -Uri $RollbackHealthUrl -TimeoutSec 15
} catch {
    if ($null -eq $_.Exception.Response) { throw }
    $health = [pscustomobject]@{ StatusCode = [int]$_.Exception.Response.StatusCode }
}
if ($health.StatusCode -notin 200, 503) { throw "Rollback health endpoint is unreachable: HTTP $($health.StatusCode)" }
Write-Output "Backup and restore verification passed for $Database. Rollback health endpoint responded HTTP $($health.StatusCode)."
