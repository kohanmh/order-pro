[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$CustomerId = $(if ($env:ORDERPRO_E2E_CUSTOMER_ID) { [Guid]$env:ORDERPRO_E2E_CUSTOMER_ID } else { [Guid]::Empty }),
    [Guid]$StoreId = $(if ($env:ORDERPRO_E2E_STORE_ID) { [Guid]$env:ORDERPRO_E2E_STORE_ID } else { [Guid]::Empty }),
    [Guid]$OfferId = $(if ($env:ORDERPRO_E2E_OFFER_ID) { [Guid]$env:ORDERPRO_E2E_OFFER_ID } else { [Guid]::Empty }),
    [Guid]$ProductId = $(if ($env:ORDERPRO_E2E_PRODUCT_ID) { [Guid]$env:ORDERPRO_E2E_PRODUCT_ID } else { [Guid]::Empty }),
    [long]$ExpectedUnitPriceMinorUnits = $(if ($env:ORDERPRO_E2E_EXPECTED_OFFER_PRICE) { [long]$env:ORDERPRO_E2E_EXPECTED_OFFER_PRICE } else { -1 })
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $CustomerId -eq [Guid]::Empty -or $StoreId -eq [Guid]::Empty -or $OfferId -eq [Guid]::Empty -or $ProductId -eq [Guid]::Empty -or $ExpectedUnitPriceMinorUnits -lt 0) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN, ORDERPRO_E2E_CUSTOMER_ID, ORDERPRO_E2E_STORE_ID, ORDERPRO_E2E_OFFER_ID, ORDERPRO_E2E_PRODUCT_ID and ORDERPRO_E2E_EXPECTED_OFFER_PRICE.'
}

$headers = @{ Authorization = "Bearer $AccessToken" }
$idempotencyKey = "qa-offer-cart-$([Guid]::NewGuid().ToString('N'))"
$applyBody = @{
    customerId = $CustomerId
    storeId = $StoreId
    idempotencyKey = $idempotencyKey
} | ConvertTo-Json

Invoke-RestMethod -Method Post -Uri "$BaseUrl/v1/sales-ai/offers/$OfferId/apply" -Headers $headers -ContentType 'application/json' -Body $applyBody | Out-Null
$carts = Invoke-RestMethod -Method Get -Uri "$BaseUrl/v1/ordering/carts/?storeId=$StoreId" -Headers $headers

$cartList = if ($carts -is [array]) { $carts } elseif ($carts.items) { $carts.items } else { @($carts) }
$cart = $cartList | Where-Object { $_.customerId -eq $CustomerId -and ($_.storeId -eq $StoreId -or $_.storeId -eq $StoreId.ToString()) } | Select-Object -First 1
if ($null -eq $cart) { throw 'No cart for the requested customer and store was returned.' }

$lines = @()
foreach ($branch in @($cart.vendorBranches)) { $lines += @($branch.items) }
$line = $lines | Where-Object { $_.product.id -eq $ProductId -or $_.product.id -eq $ProductId.ToString() } | Select-Object -First 1
if ($null -eq $line) { throw 'The offer product was not added to the cart.' }
if ([long]$line.unitPriceMinorUnits -ne $ExpectedUnitPriceMinorUnits) {
    throw "Offer price mismatch. Expected $ExpectedUnitPriceMinorUnits, actual $($line.unitPriceMinorUnits)."
}

[pscustomobject]@{
    OfferId = $OfferId
    ProductId = $ProductId
    CartId = $cart.id
    Quantity = $line.quantity
    UnitPriceMinorUnits = $line.unitPriceMinorUnits
    DiscountMinorUnits = $cart.discountMinorUnits
    Status = 'PASS'
}
