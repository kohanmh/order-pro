[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$VisitId = $(if ($env:ORDERPRO_E2E_VISIT_ID) { [Guid]$env:ORDERPRO_E2E_VISIT_ID } else { [Guid]::Empty }),
    [decimal]$Latitude = $(if ($env:ORDERPRO_E2E_LATITUDE) { [decimal]$env:ORDERPRO_E2E_LATITUDE } else { 35.6892 }),
    [decimal]$Longitude = $(if ($env:ORDERPRO_E2E_LONGITUDE) { [decimal]$env:ORDERPRO_E2E_LONGITUDE } else { 51.3890 })
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $VisitId -eq [Guid]::Empty) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN and ORDERPRO_E2E_VISIT_ID.'
}

$base = $BaseUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'sales' }

function Invoke-Json([string]$Method, [string]$Path, [object]$Body = $null) {
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $headers; ContentType = 'application/json' }
    if ($null -ne $Body) { $params.Body = $Body | ConvertTo-Json -Depth 20 }
    Invoke-RestMethod @params
}

$profile = Invoke-Json 'GET' '/v1/fieldsales/profile'
$plan = Invoke-Json 'GET' '/v1/fieldsales/weekly-plans'
$sync = Invoke-Json 'GET' '/v1/fieldsales/sync?limit=100'
$before = Invoke-Json 'GET' "/v1/fieldsales/visits/$VisitId"

$started = Invoke-Json 'POST' '/v1/fieldsales/visits/start' @{ visitId = $VisitId }
$checkIn = Invoke-Json 'POST' '/v1/fieldsales/visits/check-in' @{
    visitId = $VisitId
    latitude = $Latitude
    longitude = $Longitude
}
if (-not $checkIn.verified) { throw "GPS check-in was not verified: $($checkIn | ConvertTo-Json -Compress)" }

$operationId = "qa-assisted-$([Guid]::NewGuid().ToString('N'))"
$assisted = Invoke-Json 'POST' '/v1/fieldsales/assisted-orders' @{
    visitId = $VisitId
    clientOperationId = $operationId
}
$assistedOrderId = if ($assisted.id) { [Guid]$assisted.id } elseif ($assisted.orderId) { [Guid]$assisted.orderId } else { [Guid]::Empty }
if ($assistedOrderId -eq [Guid]::Empty) { throw "Assisted order response has no order id: $($assisted | ConvertTo-Json -Compress)" }

$replay = Invoke-Json 'POST' '/v1/fieldsales/assisted-orders' @{
    visitId = $VisitId
    clientOperationId = $operationId
}
if (-not $replay.isReplay) { throw "Repeated assisted order was not marked as replay: $($replay | ConvertTo-Json -Compress)" }

$completed = Invoke-Json 'POST' '/v1/fieldsales/visits/complete' @{
    visitId = $VisitId
    outcome = 'ordered'
    assistedOrderId = $assistedOrderId
    note = 'OrderPro QA Stage'
}

$after = Invoke-Json 'GET' "/v1/fieldsales/visits/$VisitId"
if ($after.status -ne 'done' -or $after.outcome -ne 'ordered') {
    throw "Visit lifecycle did not complete: $($after | ConvertTo-Json -Compress)"
}

Write-Output "FieldSales Stage E2E passed: profile, weekly-plans, sync, GPS check-in, assisted order idempotency and ordered visit completion. Visit=$VisitId; AssistedOrder=$assistedOrderId"

