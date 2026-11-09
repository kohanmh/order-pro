[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$CustomerId = $(if ($env:ORDERPRO_E2E_CUSTOMER_ID) { [Guid]$env:ORDERPRO_E2E_CUSTOMER_ID } else { [Guid]::Empty }),
    [Guid]$StoreId = $(if ($env:ORDERPRO_E2E_STORE_ID) { [Guid]$env:ORDERPRO_E2E_STORE_ID } else { [Guid]::Empty }),
    [Guid]$ProductId = $(if ($env:ORDERPRO_E2E_PRODUCT_ID) { [Guid]$env:ORDERPRO_E2E_PRODUCT_ID } else { [Guid]::Empty }),
    [Guid]$PaymentMethodId = $(if ($env:ORDERPRO_E2E_PAYMENT_METHOD_ID) { [Guid]$env:ORDERPRO_E2E_PAYMENT_METHOD_ID } else { [Guid]::Empty }),
    [Guid]$DeliveryMethodId = $(if ($env:ORDERPRO_E2E_DELIVERY_METHOD_ID) { [Guid]$env:ORDERPRO_E2E_DELIVERY_METHOD_ID } else { [Guid]::Empty }),
    [Guid]$OfferId = $(if ($env:ORDERPRO_E2E_OFFER_ID) { [Guid]$env:ORDERPRO_E2E_OFFER_ID } else { [Guid]::Empty }),
    [int]$Quantity = $(if ($env:ORDERPRO_E2E_QUANTITY) { [int]$env:ORDERPRO_E2E_QUANTITY } else { 1 }),
    [int]$PollSeconds = 90,
    [long]$ExpectedOfferPriceMinorUnits = $(if ($env:ORDERPRO_E2E_EXPECTED_OFFER_PRICE) { [long]$env:ORDERPRO_E2E_EXPECTED_OFFER_PRICE } else { -1 })
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $CustomerId -eq [Guid]::Empty -or $StoreId -eq [Guid]::Empty -or $ProductId -eq [Guid]::Empty -or $PaymentMethodId -eq [Guid]::Empty -or $DeliveryMethodId -eq [Guid]::Empty) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN, CUSTOMER_ID, STORE_ID, PRODUCT_ID, PAYMENT_METHOD_ID and DELIVERY_METHOD_ID.'
}

$base = $BaseUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'customer' }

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

function First-Value([object]$Object, [string[]]$Names) {
    foreach ($name in $Names) {
        if ($Object.$name) { return $Object.$name }
        if ($Object.data -and $Object.data.$name) { return $Object.data.$name }
        if ($Object.result -and $Object.result.$name) { return $Object.result.$name }
    }
    return $null
}

$openKey = "qa-cart-$([Guid]::NewGuid().ToString('N'))"
$cart = Invoke-Json 'POST' '/v1/ordering/carts/' @{ customerId = $CustomerId; storeId = $StoreId; idempotencyKey = $openKey }
$cartId = [Guid](First-Value $cart @('id', 'cartId'))
if ($cartId -eq [Guid]::Empty) { throw 'Open cart did not return a cart id.' }

if ($OfferId -ne [Guid]::Empty) {
    Invoke-Json 'POST' "/v1/sales-ai/offers/$OfferId/apply" @{
        customerId = $CustomerId
        storeId = $StoreId
        idempotencyKey = "qa-offer-order-$([Guid]::NewGuid().ToString('N'))"
    } | Out-Null
} else {
    $addKey = "qa-add-$([Guid]::NewGuid().ToString('N'))"
    Invoke-Json 'POST' '/v1/ordering/carts/add-products' @{
        customerId = $CustomerId
        storeId = $StoreId
        lines = @(@{ productId = $ProductId; quantity = $Quantity })
        idempotencyKey = $addKey
    } | Out-Null
}

$cart = Invoke-Json 'GET' "/v1/ordering/carts/$cartId"
$lines = @()
foreach ($branch in @($cart.vendorBranches)) { $lines += @($branch.items) }
$line = $lines | Where-Object { $_.product.id -eq $ProductId -or $_.product.id -eq $ProductId.ToString() } | Select-Object -First 1
if ($null -eq $line) { throw 'Product was not found in the cart after add-products.' }
if ([int]$line.quantity -lt $Quantity) { throw "Cart quantity is $($line.quantity), expected at least $Quantity." }
if ($ExpectedOfferPriceMinorUnits -ge 0 -and [long]$line.unitPriceMinorUnits -ne $ExpectedOfferPriceMinorUnits) {
    throw "Offer price mismatch. Expected $ExpectedOfferPriceMinorUnits, actual $($line.unitPriceMinorUnits)."
}

$preview = Invoke-Json 'POST' "/v1/ordering/carts/$cartId/checkout/preview" @{
    paymentMethodId = $PaymentMethodId
    deliveryMethodId = $DeliveryMethodId
}
$previewTotal = First-Value $preview @('totalMinorUnits', 'payableMinorUnits', 'grandTotalMinorUnits')
if ($null -eq $previewTotal) { throw 'Checkout preview did not return a payable total.' }

$checkoutKey = "qa-checkout-$([Guid]::NewGuid().ToString('N'))"
$checkout = Invoke-Json 'POST' "/v1/ordering/carts/$cartId/checkout" @{
    paymentMethodId = $PaymentMethodId
    deliveryMethodId = $DeliveryMethodId
    cartRowVersion = $cart.rowVersion
    idempotencyKey = $checkoutKey
}
$orderId = [Guid](First-Value $checkout @('orderId', 'id'))
if ($orderId -eq [Guid]::Empty -and $checkout.order) { $orderId = [Guid](First-Value $checkout.order @('orderId', 'id')) }
if ($orderId -eq [Guid]::Empty) { throw 'Checkout did not return an order id.' }

$replay = Invoke-Json 'POST' "/v1/ordering/carts/$cartId/checkout" @{
    paymentMethodId = $PaymentMethodId
    deliveryMethodId = $DeliveryMethodId
    cartRowVersion = $cart.rowVersion
    idempotencyKey = $checkoutKey
}
$replayedOrderId = [Guid](First-Value $replay @('orderId', 'id'))
if ($replayedOrderId -ne [Guid]::Empty -and $replayedOrderId -ne $orderId) { throw 'Repeated checkout idempotency key returned a different order.' }

$deadline = (Get-Date).AddSeconds($PollSeconds)
$order = $null
do {
    Start-Sleep -Seconds 3
    $order = Invoke-Json 'GET' "/v1/orders/$orderId`?customerId=$CustomerId`&storeId=$StoreId"
    $status = [string](First-Value $order @('status', 'orderStatus'))
} while ($status -in @('', 'Pending', 'Processing', 'AwaitingPayment') -and (Get-Date) -lt $deadline)

if ($null -eq $order) { throw 'Order status could not be read.' }
if ($status -in @('Failed', 'Cancelled', 'Rejected')) { throw "Order reached terminal failure status: $status" }

[pscustomobject]@{
    CartId = $cartId
    OrderId = $orderId
    PreviewTotalMinorUnits = $previewTotal
    FinalStatus = $status
    Status = 'PASS'
}
