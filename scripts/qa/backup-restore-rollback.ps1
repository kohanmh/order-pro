[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$SqlServer = $env:ORDERPRO_QA_SQL_SERVER,
    [string]$SqlUser = $env:ORDERPRO_QA_SQL_USER,
    [string]$SqlPassword = $env:ORDERPRO_QA_SQL_PASSWORD,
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
$sqlcmdAuth = @('-b', '-S', $SqlServer)
if (-not [string]::IsNullOrWhiteSpace($SqlUser)) {
    if ([string]::IsNullOrWhiteSpace($SqlPassword)) { throw 'SqlPassword is required when SqlUser is supplied.' }
    $sqlcmdAuth += @('-U', $SqlUser, '-P', $SqlPassword)
}
if ($PSCmdlet.ShouldProcess($Database, 'Backup database')) {
    $backupOutput = & sqlcmd @sqlcmdAuth -Q "BACKUP DATABASE [$Database] TO DISK = N'$BackupFile' WITH INIT, CHECKSUM, STATS=5" 2>&1
    $backupOutput | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "SQL backup failed with exit code $LASTEXITCODE." }
}
if (-not (Test-Path -LiteralPath $BackupFile)) {
    Write-Output "Backup file is stored on the SQL Server host and is not visible to the QA runner: $BackupFile"
}

if ($PSCmdlet.ShouldProcess($Database, 'Verify backup')) {
    $verifyOutput = & sqlcmd @sqlcmdAuth -Q "RESTORE VERIFYONLY FROM DISK = N'$BackupFile' WITH CHECKSUM" 2>&1
    $verifyOutput | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "SQL backup verification failed with exit code $LASTEXITCODE." }
}

if (-not [string]::IsNullOrWhiteSpace($RestoreDatabase)) {
    if ($RestoreDatabase -notmatch '(?i)(qa|test|stage|dev|disposable)') {
        throw "Refusing restore database '$RestoreDatabase'. The target name must identify a non-production QA/Test/Stage/Dev database."
    }
    if ($PSCmdlet.ShouldProcess($RestoreDatabase, 'Restore QA backup')) {
        $restoreOutput = & sqlcmd @sqlcmdAuth -Q "RESTORE DATABASE [$RestoreDatabase] FROM DISK = N'$BackupFile' WITH REPLACE, RECOVERY, CHECKSUM, STATS=5" 2>&1
        $restoreOutput | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "SQL restore failed with exit code $LASTEXITCODE." }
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
