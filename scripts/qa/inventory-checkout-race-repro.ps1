[CmdletBinding()]
param(
    [string]$BaseUrl = 'http://localhost:5000',
    [string]$OldManifestPath = (Join-Path $PSScriptRoot 'reports/qa-fixtures-20261111141358.json'),
    [string]$FixturePath = (Join-Path $PSScriptRoot 'reports/qa-fixtures-20261115055416.json'),
    [string]$QaPassword = $env:ORDERPRO_QA_RACE_PASSWORD,
    [string]$ReportPath = (Join-Path $PSScriptRoot ('reports/inventory-race-repro-{0}.json' -f (Get-Date -Format 'yyyyMMddHHmmss')))
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($QaPassword)) { throw 'Set ORDERPRO_QA_RACE_PASSWORD for the QA fixture users.' }
if ($BaseUrl -notmatch '^http://localhost(:\d+)?$') { throw 'This script runs only against a local QA API.' }
$old = Get-Content $OldManifestPath -Raw | ConvertFrom-Json
$fixture = Get-Content $FixturePath -Raw | ConvertFrom-Json
$base = $BaseUrl.TrimEnd('/')

function Login([string]$Kind, [string]$ClientId) {
    $body = @{ username = $old.entities.$Kind.details.email; password = $QaPassword } | ConvertTo-Json
    $result = Invoke-RestMethod -Method Post -Uri "$base/v1/auth/login" -Headers @{ clientId = $ClientId } -ContentType 'application/json' -Body $body
    if ($result.accessToken) { return $result.accessToken }
    return $result.data.accessToken
}

$admin = Login 'user-Admin' 'admin'
$adminHeaders = @{ Authorization = "Bearer $admin" }
$stockPath = "$base/v1/inventory/admin/stocks/$($fixture.entities.stock.id)"
$stock = Invoke-RestMethod -Uri $stockPath -Headers $adminHeaders
if ($stock.available -ne 1) {
    $delta = 1 - [decimal]$stock.available
    $body = @{
        productId = $fixture.entities.product.id
        warehouseId = $fixture.entities.warehouse.id
        quantity = $delta
        rowVersion = $stock.rowVersion
        idempotencyKey = 'qa-inventory-race-adjust-' + [Guid]::NewGuid().ToString('N')
        correlationId = [Guid]::NewGuid().ToString('D')
    } | ConvertTo-Json
    Invoke-RestMethod -Method Post -Uri "$base/v1/inventory/admin/stock/adjust" -Headers $adminHeaders -ContentType 'application/json' -Body $body | Out-Null
}
$stockBefore = Invoke-RestMethod -Uri $stockPath -Headers $adminHeaders
if ($stockBefore.available -ne 1) { throw "Expected exactly one available unit, got $($stockBefore.available)." }

$participants = @(
    @{ kind = 'user-Customer'; customer = 'customer'; store = 'store' },
    @{ kind = 'user-CustomerRace'; customer = 'raceCustomer'; store = 'raceStore' }
)
$prepared = @()
foreach ($participant in $participants) {
    $token = Login $participant.kind 'customer'
    $headers = @{ Authorization = "Bearer $token"; clientId = 'customer' }
    $customerId = $fixture.entities.($participant.customer).id
    $storeId = $fixture.entities.($participant.store).id
    $body = @{ customerId = $customerId; storeId = $storeId; idempotencyKey = 'qa-race-cart-' + [Guid]::NewGuid().ToString('N') } | ConvertTo-Json
    $cart = Invoke-RestMethod -Method Post -Uri "$base/v1/ordering/carts/" -Headers $headers -ContentType 'application/json' -Body $body
    $body = @{ customerId = $customerId; storeId = $storeId; lines = @(@{ productId = $fixture.entities.product.id; quantity = 1 }); idempotencyKey = 'qa-race-add-' + [Guid]::NewGuid().ToString('N') } | ConvertTo-Json -Depth 5
    $added = Invoke-RestMethod -Method Post -Uri "$base/v1/ordering/carts/add-products" -Headers $headers -ContentType 'application/json' -Body $body
    if (@($added.added).Count -ne 1 -or @($added.skipped).Count -ne 0) { throw "Product was not added for $($participant.kind)." }
    $current = Invoke-RestMethod -Uri "$base/v1/ordering/carts/$($cart.id)" -Headers $headers
    $prepared += [pscustomobject]@{ kind = $participant.kind; customerId = $customerId; storeId = $storeId; cartId = $cart.id; rowVersion = $current.rowVersion; token = $token }
}

$http = [Net.Http.HttpClient]::new()
try {
    $pending = @()
    foreach ($participant in $prepared) {
        $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post, "$base/v1/ordering/carts/$($participant.cartId)/checkout")
        $request.Headers.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $participant.token)
        $request.Headers.Add('clientId', 'customer')
        $body = @{ paymentMethodId = $fixture.entities.paymentMethod.id; deliveryMethodId = $fixture.entities.deliveryMethod.id; cartRowVersion = $participant.rowVersion; idempotencyKey = 'qa-race-checkout-' + [Guid]::NewGuid().ToString('N') } | ConvertTo-Json
        $request.Content = [Net.Http.StringContent]::new($body, [Text.Encoding]::UTF8, 'application/json')
        $pending += [pscustomobject]@{ kind = $participant.kind; task = $http.SendAsync($request) }
    }
    [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($pending | ForEach-Object { $_.task }))
    $outcomes = @()
    foreach ($item in $pending) {
        $response = $item.task.Result
        $content = $response.Content.ReadAsStringAsync().Result
        $outcomes += [pscustomobject]@{ kind = $item.kind; httpStatus = [int]$response.StatusCode; response = ($content | ConvertFrom-Json) }
    }
} finally { $http.Dispose() }

$deadline = (Get-Date).AddSeconds(60)
do {
    Start-Sleep -Seconds 3
    $statuses = @()
    foreach ($outcome in $outcomes) {
        if ($outcome.response.orderId) {
            $order = Invoke-RestMethod -Uri "$base/v1/ordering/admin/orders/$($outcome.response.orderId)" -Headers $adminHeaders
            $statuses += [pscustomobject]@{ orderId = $outcome.response.orderId; status = $order.status }
        }
    }
    $unfinished = @($statuses | Where-Object { $_.status -in @('Pending', 'PendingReservation', 'Processing') })
} while ($unfinished.Count -gt 0 -and (Get-Date) -lt $deadline)

$stockAfter = Invoke-RestMethod -Uri $stockPath -Headers $adminHeaders
$report = [pscustomobject]@{
    executedAtUtc = [DateTime]::UtcNow.ToString('o')
    fixture = $fixture.prefix
    stockId = $fixture.entities.stock.id
    stockBefore = @{ onHand = $stockBefore.onHand; reserved = $stockBefore.reserved; available = $stockBefore.available }
    outcomes = $outcomes
    finalOrders = $statuses
    stockAfter = @{ onHand = $stockAfter.onHand; reserved = $stockAfter.reserved; available = $stockAfter.available }
}
$report | ConvertTo-Json -Depth 8 | Set-Content $ReportPath -Encoding utf8
Write-Output "Report: $ReportPath"
$outcomes | ForEach-Object { Write-Output "$($_.kind): HTTP $($_.httpStatus), order=$($_.response.orderId), error=$($_.response.title)" }
$statuses | ForEach-Object { Write-Output "Order $($_.orderId): $($_.status)" }
Write-Output "Stock available after race: $($stockAfter.available)"
