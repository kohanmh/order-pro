Set-Location 'C:\Users\Kiani\Desktop\Projects\OrderPro'

$failedTests = @()

Get-ChildItem -Recurse -Filter '*Tests.csproj' | ForEach-Object {
    Write-Host "`n=== Running $($_.FullName) ===" -ForegroundColor Cyan

    dotnet test $_.FullName --configuration Release --verbosity minimal

    if ($LASTEXITCODE -ne 0) {
        $failedTests += $_.FullName
    }
}

if ($failedTests.Count -gt 0) {
    Write-Host "`nFailed test projects:" -ForegroundColor Red
    $failedTests | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    exit 1
}

Write-Host "`nAll backend tests passed." -ForegroundColor Green
