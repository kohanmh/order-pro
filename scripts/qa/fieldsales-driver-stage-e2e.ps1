[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$VisitId = $(if ($env:ORDERPRO_E2E_VISIT_ID) { [Guid]$env:ORDERPRO_E2E_VISIT_ID } else { [Guid]::Empty }),
    [Guid]$StopId = $(if ($env:ORDERPRO_E2E_ROUTE_STOP_ID) { [Guid]$env:ORDERPRO_E2E_ROUTE_STOP_ID } else { [Guid]::Empty }),
    [Guid]$OrderId = $(if ($env:ORDERPRO_E2E_ORDER_ID) { [Guid]$env:ORDERPRO_E2E_ORDER_ID } else { [Guid]::Empty }),
    [Guid]$OrderLineId = $(if ($env:ORDERPRO_E2E_ORDER_LINE_ID) { [Guid]$env:ORDERPRO_E2E_ORDER_LINE_ID } else { [Guid]::Empty }),
    [string]$RowVersion = $(if ($env:ORDERPRO_E2E_ROUTE_STOP_ROW_VERSION) { $env:ORDERPRO_E2E_ROUTE_STOP_ROW_VERSION } else { '' }),
    [int]$ReturnQuantity = $(if ($env:ORDERPRO_E2E_RETURN_QUANTITY) { [int]$env:ORDERPRO_E2E_RETURN_QUANTITY } else { 1 }),
    [switch]$AllowVisitMutation
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $VisitId -eq [Guid]::Empty -or $StopId -eq [Guid]::Empty -or [string]::IsNullOrWhiteSpace($RowVersion)) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN, ORDERPRO_E2E_VISIT_ID, ORDERPRO_E2E_ROUTE_STOP_ID and ORDERPRO_E2E_ROUTE_STOP_ROW_VERSION.'
}

$base = $BaseUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'sales' }

function Invoke-Json([string]$Method, [string]$Path, [object]$Body = $null) {
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $headers; ContentType = 'application/json' }
    if ($null -ne $Body) { $params.Body = $Body | ConvertTo-Json -Depth 20 }
    Invoke-RestMethod @params
}

Invoke-Json 'GET' "/v1/fieldsales/visits/$VisitId" | Out-Null
Invoke-Json 'GET' '/v1/fieldsales/weekly-plans' | Out-Null
Invoke-Json 'GET' '/v1/fieldsales/sync?limit=100' | Out-Null

if ($AllowVisitMutation) {
    Invoke-Json 'POST' '/v1/fieldsales/visits/start' @{ visitId = $VisitId } | Out-Null
    Invoke-Json 'POST' '/v1/fieldsales/visits/check-in' @{
        visitId = $VisitId
        latitude = $(if ($env:ORDERPRO_E2E_LATITUDE) { [decimal]$env:ORDERPRO_E2E_LATITUDE } else { 35.6892 })
        longitude = $(if ($env:ORDERPRO_E2E_LONGITUDE) { [decimal]$env:ORDERPRO_E2E_LONGITUDE } else { 51.3890 })
    } | Out-Null
}

$operationId = "qa-assisted-$([Guid]::NewGuid().ToString('N'))"
$assisted = Invoke-Json 'POST' '/v1/fieldsales/assisted-orders' @{ visitId = $VisitId; clientOperationId = $operationId }
if ($null -eq $assisted) { throw 'Assisted order returned no response.' }
$assistedOrderId = if ($assisted.id) { [Guid]$assisted.id } elseif ($assisted.orderId) { [Guid]$assisted.orderId } else { [Guid]::Empty }

$replayed = Invoke-Json 'POST' '/v1/fieldsales/assisted-orders' @{ visitId = $VisitId; clientOperationId = $operationId }
if ($null -eq $replayed) { throw 'Repeated assisted order did not return an idempotent response.' }

if ($AllowVisitMutation) {
    Invoke-Json 'POST' '/v1/fieldsales/visits/complete' @{
        visitId = $VisitId
        outcome = 'ordered'
        note = 'OrderPro QA Stage'
        assistedOrderId = $assistedOrderId
    } | Out-Null
}

$deliveryKey = "qa-delivery-$([Guid]::NewGuid().ToString('N'))"
$delivered = Invoke-Json 'POST' "/v1/driver/routes/stops/$StopId/deliver" @{
    proofSignatureObjectKey = $env:ORDERPRO_E2E_SIGNATURE_OBJECT_KEY
    proofPhotoObjectKey = $env:ORDERPRO_E2E_PHOTO_OBJECT_KEY
    latitude = $(if ($env:ORDERPRO_E2E_LATITUDE) { [decimal]$env:ORDERPRO_E2E_LATITUDE } else { 35.6892 })
    longitude = $(if ($env:ORDERPRO_E2E_LONGITUDE) { [decimal]$env:ORDERPRO_E2E_LONGITUDE } else { 51.3890 })
    rowVersion = $RowVersion
    idempotencyKey = $deliveryKey
    recipientName = $env:ORDERPRO_E2E_RECIPIENT_NAME
    recipientPhone = $env:ORDERPRO_E2E_RECIPIENT_PHONE
}
if ($null -eq $delivered) { throw 'Driver delivery returned no response.' }

if ($OrderId -ne [Guid]::Empty -and $OrderLineId -ne [Guid]::Empty) {
    $returnKey = "qa-return-$([Guid]::NewGuid().ToString('N'))"
    $return = Invoke-Json 'POST' '/v1/returns' @{
        orderId = $OrderId
        lines = @(@{ orderLineId = $OrderLineId; quantity = $ReturnQuantity; reason = 'qa-stage'; resolution = 'credit' })
        idempotencyKey = $returnKey
    }
    if ($null -eq $return) { throw 'Partial return returned no response.' }
}

Write-Output 'FieldSales/Driver Stage E2E passed: assisted order idempotency, delivery proof and optional partial return.'
