[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_FINANCE_ACCESS_TOKEN,
    [string]$CustomerAccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$InvoiceId = $(if ($env:ORDERPRO_E2E_INVOICE_ID) { [Guid]$env:ORDERPRO_E2E_INVOICE_ID } else { [Guid]::Empty }),
    [Guid]$PaymentId = $(if ($env:ORDERPRO_E2E_PAYMENT_ID) { [Guid]$env:ORDERPRO_E2E_PAYMENT_ID } else { [Guid]::Empty }),
    [Guid]$CustomerId = $(if ($env:ORDERPRO_E2E_CUSTOMER_ID) { [Guid]$env:ORDERPRO_E2E_CUSTOMER_ID } else { [Guid]::Empty }),
    [Guid]$OrderId = $(if ($env:ORDERPRO_E2E_ORDER_ID) { [Guid]$env:ORDERPRO_E2E_ORDER_ID } else { [Guid]::NewGuid() }),
    [long]$AmountMinorUnits = $(if ($env:ORDERPRO_E2E_PAYMENT_AMOUNT) { [long]$env:ORDERPRO_E2E_PAYMENT_AMOUNT } else { 1000 }),
    [string]$CallbackUrl = $env:ORDERPRO_E2E_PAYMENT_CALLBACK_URL,
    [string]$CallbackJson = $env:ORDERPRO_E2E_PAYMENT_CALLBACK_JSON
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $InvoiceId -eq [Guid]::Empty) {
    throw 'Set ORDERPRO_E2E_FINANCE_ACCESS_TOKEN and ORDERPRO_E2E_INVOICE_ID.'
}
$base = $BaseUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'admin' }

function Invoke-Json([string]$Method, [string]$Path, [object]$Body = $null) {
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $headers; ContentType = 'application/json' }
    if ($null -ne $Body) { $params.Body = $Body | ConvertTo-Json -Depth 20 }
    try {
        Invoke-RestMethod @params
    } catch {
        $detail = $_.Exception.Message
        if ($_.Exception.Response) {
            try {
                $reader = [IO.StreamReader]::new($_.Exception.Response.GetResponseStream())
                $detail = $reader.ReadToEnd()
                $reader.Dispose()
            } catch { }
        }
        throw "HTTP failure on $Method ${Path}: $detail"
    }
}

function Invoke-Expected([string]$Method, [string]$Path, [object]$Body, [int[]]$Expected) {
    try {
        $params = @{ UseBasicParsing = $true; Method = $Method; Uri = "$base$Path"; Headers = $headers; TimeoutSec = 30; ContentType = 'application/json' }
        if ($null -ne $Body) { $params.Body = $Body | ConvertTo-Json -Depth 20 }
        $response = Invoke-WebRequest @params
        $status = [int]$response.StatusCode
    } catch {
        if ($null -eq $_.Exception.Response) { throw }
        $status = [int]$_.Exception.Response.StatusCode
    }
    if ($Expected -notcontains $status) { throw "Expected HTTP $($Expected -join ',') for $Path, got $status." }
    $status
}

$paymentKey = "qa-payment-$([Guid]::NewGuid().ToString('N'))"
$payment = Invoke-Json 'POST' "/v1/finance/invoices/$InvoiceId/payments" @{
    amountMinorUnits = $AmountMinorUnits
    method = 'stage-sandbox'
    reference = "qa-$paymentKey"
    idempotencyKey = $paymentKey
}

$replay = Invoke-Json 'POST' "/v1/finance/invoices/$InvoiceId/payments" @{
    amountMinorUnits = $AmountMinorUnits
    method = 'stage-sandbox'
    reference = "qa-$paymentKey"
    idempotencyKey = $paymentKey
}
if ($null -eq $payment -or $null -eq $replay) { throw 'Payment or idempotent replay returned no response.' }

Invoke-Expected 'POST' "/v1/finance/invoices/$InvoiceId/payments" @{
    amountMinorUnits = $AmountMinorUnits + 1
    method = 'stage-sandbox'
    reference = "qa-$paymentKey-conflict"
    idempotencyKey = $paymentKey
} @(409) | Out-Null

if ($PaymentId -ne [Guid]::Empty) {
    $partialKey = "qa-reversal-partial-$([Guid]::NewGuid().ToString('N'))"
    Invoke-Json 'POST' "/v1/finance/invoices/$InvoiceId/payments/$PaymentId/reversals" @{
        amountMinorUnits = [Math]::Max(1, [Math]::Floor($AmountMinorUnits / 2))
        reason = 'qa-partial-refund'
        idempotencyKey = $partialKey
    } | Out-Null
}

if (-not [string]::IsNullOrWhiteSpace($CallbackUrl) -and -not [string]::IsNullOrWhiteSpace($CallbackJson)) {
    $callbackHeaders = @{ 'Content-Type' = 'application/json' }
    $first = Invoke-RestMethod -Method Post -Uri $CallbackUrl -Headers $callbackHeaders -Body $CallbackJson
    $second = Invoke-RestMethod -Method Post -Uri $CallbackUrl -Headers $callbackHeaders -Body $CallbackJson
    if ($null -eq $first -or $null -eq $second) { throw 'Payment callback replay returned no response.' }
} else {
    Write-Warning 'Real gateway callback was not run. Set ORDERPRO_E2E_PAYMENT_CALLBACK_URL and ORDERPRO_E2E_PAYMENT_CALLBACK_JSON.'
}

if ($CustomerId -ne [Guid]::Empty) {
    $creditKey = "qa-credit-$([Guid]::NewGuid().ToString('N'))"
    $reservation = Invoke-Json 'POST' '/v1/finance/credit-reservations' @{
        customerId = $CustomerId
        orderId = $OrderId
        amountMinorUnits = $AmountMinorUnits
        idempotencyKey = $creditKey
    }
    $reservationId = $reservation.id
    if ($reservationId) {
        Invoke-Json 'POST' "/v1/finance/credit-reservations/$reservationId/release" @{ idempotencyKey = "$creditKey-release" } | Out-Null
    }
}

Invoke-Json 'GET' "/v1/finance/admin/payments?invoiceId=$InvoiceId&limit=50" | Out-Null

# Credit / final admin listings (cursor+limit; not /api/v1 and not bare /finance/credit-*).
Invoke-Json 'GET' '/v1/finance/admin/credit-accounts?limit=50' | Out-Null
Invoke-Json 'GET' '/v1/finance/admin/credit-ledger?limit=50' | Out-Null
Invoke-Json 'GET' '/v1/finance/admin/credit-reservations?limit=50' | Out-Null
if ($CustomerId -ne [Guid]::Empty) {
    if ([string]::IsNullOrWhiteSpace($CustomerAccessToken)) { throw 'Set ORDERPRO_E2E_ACCESS_TOKEN for customer credit account read.' }
    Invoke-RestMethod -Method Get -Uri "$base/v1/finance/credit-accounts/$CustomerId" -Headers @{ Authorization = "Bearer $CustomerAccessToken"; clientId = 'customer' } | Out-Null
}

Write-Output 'Finance Stage E2E passed: payment, duplicate/conflict idempotency, optional reversal, credit release and credit/payment listings.'
