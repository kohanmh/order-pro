[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$ProductId = $(if ($env:ORDERPRO_PRODUCT_ID) { [Guid]$env:ORDERPRO_PRODUCT_ID } else { [Guid]::Empty })
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken)) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN to a Stage user token.'
}

$headers = @{ Authorization = "Bearer $AccessToken" }
$checks = @(
    @{ Name = 'Catalog capabilities'; Uri = "$BaseUrl/v1/catalog/capabilities" },
    @{ Name = 'Pricing capabilities'; Uri = "$BaseUrl/v1/pricing/capabilities" },
    @{ Name = 'Engagement capabilities'; Uri = "$BaseUrl/v1/engagement/capabilities" },
    @{ Name = 'Marketing intelligence dashboard'; Uri = "$BaseUrl/v1/marketing-intel/dashboard" }
)

$results = @()
foreach ($check in $checks) {
    try {
        $response = Invoke-WebRequest -UseBasicParsing -Method Get -Uri $check.Uri -Headers $headers
        if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 300) {
            throw "HTTP $($response.StatusCode)"
        }

        $results += [pscustomobject]@{
            Check = $check.Name
            StatusCode = $response.StatusCode
            Status = 'PASS'
        }
    } catch {
        throw "$($check.Name) failed: $($_.Exception.Message)"
    }
}

if ($ProductId -ne [Guid]::Empty) {
    $productResponse = Invoke-WebRequest -UseBasicParsing -Method Get -Uri "$BaseUrl/v1/catalog/products/$ProductId" -Headers $headers
    if ($productResponse.StatusCode -lt 200 -or $productResponse.StatusCode -ge 300) {
        throw "Catalog product lookup failed with HTTP $($productResponse.StatusCode)."
    }

    $results += [pscustomobject]@{
        Check = 'Catalog product lookup'
        StatusCode = $productResponse.StatusCode
        Status = 'PASS'
    }
}

$results
