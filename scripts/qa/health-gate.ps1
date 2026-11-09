[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' })
)

$ErrorActionPreference = 'Stop'
$uri = "$($BaseUrl.TrimEnd('/'))/health"
try {
    $response = Invoke-WebRequest -UseBasicParsing -Uri $uri -TimeoutSec 15
} catch {
    $errorRecord = $_
    if ($null -eq $errorRecord.Exception.Response) { throw }
    $httpResponse = $errorRecord.Exception.Response
    try {
        $content = $httpResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    } catch {
        $stream = $httpResponse.GetResponseStream()
        $reader = [IO.StreamReader]::new($stream)
        $content = $reader.ReadToEnd()
        $reader.Dispose()
    }
    $response = [pscustomobject]@{
        StatusCode = [int]$httpResponse.StatusCode
        Content = $content
    }
}
$body = $response.Content | ConvertFrom-Json

$bad = @($body.entries.PSObject.Properties | Where-Object { $_.Value.status -ne 'Healthy' })
if ($response.StatusCode -ne 200 -or $body.status -ne 'Healthy' -or $bad.Count -gt 0) {
    $details = if ($bad.Count -gt 0) {
        (($bad | ForEach-Object { "$($_.Name)=$($_.Value.status)" }) -join ', ')
    } else {
        'no component details'
    }
    throw "Health gate failed: HTTP $($response.StatusCode), status '$($body.status)'; checks: $details."
}

Write-Output "Health gate passed for $BaseUrl"
