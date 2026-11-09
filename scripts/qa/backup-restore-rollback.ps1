[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$SqlServer = $env:ORDERPRO_QA_SQL_SERVER,
    [string]$Database = $env:ORDERPRO_QA_DATABASE,
    [string]$RestoreDatabase,
    [string]$BackupFile = "$env:TEMP\orderpro-$([DateTime]::UtcNow.ToString('yyyyMMddHHmmss')).bak",
    [string]$RollbackHealthUrl = $(if ($env:ORDERPRO_API_BASE_URL) { "$($env:ORDERPRO_API_BASE_URL.TrimEnd('/'))/health" } else { 'http://localhost:5000/health' }),
    [switch]$AllowDatabaseMutation
)

$ErrorActionPreference = 'Stop'
if (-not $AllowDatabaseMutation) {
    throw 'Backup/restore mutates the selected database. Re-run only against a disposable QA database with -AllowDatabaseMutation.'
}
if ([string]::IsNullOrWhiteSpace($SqlServer) -or [string]::IsNullOrWhiteSpace($Database)) {
    throw 'SqlServer and Database are required. Set ORDERPRO_QA_SQL_SERVER/ORDERPRO_QA_DATABASE or pass explicit values; no production default is used.'
}
if ($Database -notmatch '(?i)(qa|test|stage|dev|disposable)') {
    throw "Refusing database '$Database'. The target name must identify a non-production QA/Test/Stage/Dev database."
}

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { throw 'sqlcmd is required.' }
if ($PSCmdlet.ShouldProcess($Database, 'Backup database')) {
    sqlcmd -S $SqlServer -Q "BACKUP DATABASE [$Database] TO DISK = N'$BackupFile' WITH INIT, CHECKSUM, STATS=5" | Out-Host
}
if (-not (Test-Path -LiteralPath $BackupFile)) { throw "Backup file was not created: $BackupFile" }

if ($PSCmdlet.ShouldProcess($Database, 'Verify backup')) {
    sqlcmd -S $SqlServer -Q "RESTORE VERIFYONLY FROM DISK = N'$BackupFile' WITH CHECKSUM" | Out-Host
}

if (-not [string]::IsNullOrWhiteSpace($RestoreDatabase)) {
    if ($RestoreDatabase -notmatch '(?i)(qa|test|stage|dev|disposable)') {
        throw "Refusing restore database '$RestoreDatabase'. The target name must identify a non-production QA/Test/Stage/Dev database."
    }
    if ($PSCmdlet.ShouldProcess($RestoreDatabase, 'Restore QA backup')) {
        sqlcmd -S $SqlServer -Q "RESTORE DATABASE [$RestoreDatabase] FROM DISK = N'$BackupFile' WITH REPLACE, RECOVERY, CHECKSUM, STATS=5" | Out-Host
    }
}

try {
    $health = Invoke-WebRequest -UseBasicParsing -Uri $RollbackHealthUrl -TimeoutSec 15
} catch {
    if ($null -eq $_.Exception.Response) { throw }
    $health = [pscustomobject]@{ StatusCode = [int]$_.Exception.Response.StatusCode }
}
if ($health.StatusCode -notin 200, 503) { throw "Rollback health endpoint is unreachable: HTTP $($health.StatusCode)" }
Write-Output "Backup verification passed for $Database. RestoreTarget=$RestoreDatabase. Rollback health endpoint responded HTTP $($health.StatusCode)."
