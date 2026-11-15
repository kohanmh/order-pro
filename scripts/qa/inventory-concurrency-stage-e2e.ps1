[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_INVENTORY_ACCESS_TOKEN,
    [Guid]$ProductId = $(if ($env:ORDERPRO_E2E_PRODUCT_ID) { [Guid]$env:ORDERPRO_E2E_PRODUCT_ID } else { [Guid]::Empty }),
    [Guid]$WarehouseId = $(if ($env:ORDERPRO_E2E_WAREHOUSE_ID) { [Guid]$env:ORDERPRO_E2E_WAREHOUSE_ID } else { [Guid]::Empty }),
    [string]$OrderItemIds = $env:ORDERPRO_E2E_ORDER_ITEM_IDS,
    [decimal]$Quantity = $(if ($env:ORDERPRO_E2E_RESERVATION_QUANTITY) { [decimal]$env:ORDERPRO_E2E_RESERVATION_QUANTITY } else { 1 }),
    [int]$ExpectedSuccessfulReservations = $(if ($env:ORDERPRO_E2E_EXPECTED_SUCCESSFUL_RESERVATIONS) { [int]$env:ORDERPRO_E2E_EXPECTED_SUCCESSFUL_RESERVATIONS } else { 1 })
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $ProductId -eq [Guid]::Empty -or $WarehouseId -eq [Guid]::Empty -or [string]::IsNullOrWhiteSpace($OrderItemIds)) {
    throw 'Set ORDERPRO_E2E_INVENTORY_ACCESS_TOKEN, ORDERPRO_E2E_PRODUCT_ID, ORDERPRO_E2E_WAREHOUSE_ID and two comma-separated ORDERPRO_E2E_ORDER_ITEM_IDS.'
}
$orderItems = @($OrderItemIds -split ',' | ForEach-Object { [Guid]$_.Trim() })
if ($orderItems.Count -lt 2 -or $orderItems[0] -eq [Guid]::Empty -or $orderItems[1] -eq [Guid]::Empty) {
    throw 'ORDERPRO_E2E_ORDER_ITEM_IDS must contain two valid OrderItem GUIDs.'
}
$base = $BaseUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'admin' }
$correlation = [Guid]::NewGuid()

$jobScript = {
    param($Base, $Headers, $Product, $Warehouse, $OrderItem, $Qty, $Correlation)
    $body = @{
        productId = $Product
        warehouseId = $Warehouse
        orderItemId = $OrderItem
        quantity = $Qty
        expiresAtUtc = [DateTime]::UtcNow.AddMinutes(10).ToString('o')
        idempotencyKey = "qa-reservation-$([Guid]::NewGuid().ToString('N'))"
        correlationId = $Correlation
    } | ConvertTo-Json
    try {
        $response = Invoke-RestMethod -Method Post -Uri "$Base/v1/inventory/reservations" -Headers $Headers -ContentType 'application/json' -Body $body
        [pscustomobject]@{ Success = $true; Response = $response }
    } catch {
        $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
        $detail = $_.Exception.Message
        if ($_.Exception.Response) {
            try { $detail = [IO.StreamReader]::new($_.Exception.Response.GetResponseStream()).ReadToEnd() } catch { }
        }
        [pscustomobject]@{ Success = $false; Status = $status; Error = $detail }
    }
}

$jobs = 0..1 | ForEach-Object { Start-Job -ScriptBlock $jobScript -ArgumentList $base, $headers, $ProductId, $WarehouseId, $orderItems[$_], $Quantity, $correlation }
$results = $jobs | ForEach-Object { Receive-Job -Job $_ -Wait -AutoRemoveJob }
$successful = @($results | Where-Object { $_.Success -eq $true })
if ($successful.Count -ne $ExpectedSuccessfulReservations) {
    $outcomes = ($results | ForEach-Object { if ($_.Success) { 'success' } else { "$($_.Status):$($_.Error)" } }) -join '; '
    throw "Reservation race failed. Expected $ExpectedSuccessfulReservations successes, got $($successful.Count). Outcomes=$outcomes"
}

foreach ($item in $successful) {
    $reservationId = if ($item.Response.reservationId) { $item.Response.reservationId } else { $item.Response.id }
    if ($reservationId) {
        $transition = @{ idempotencyKey = "qa-release-$([Guid]::NewGuid().ToString('N'))"; correlationId = $correlation } | ConvertTo-Json
        Invoke-RestMethod -Method Post -Uri "$base/v1/inventory/admin/reservations/$reservationId/release" -Headers $headers -ContentType 'application/json' -Body $transition | Out-Null
    }
}

$operations = Invoke-RestMethod -Method Get -Uri "$base/v1/inventory/admin/operations?page=1&pageSize=100" -Headers $headers
if ($null -eq $operations) { throw 'Inventory operations endpoint returned no audit response.' }
Write-Output "Inventory race/recovery gate passed. SuccessfulReservations=$($successful.Count); Correlation=$correlation"
