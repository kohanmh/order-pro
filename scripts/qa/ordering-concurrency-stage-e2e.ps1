[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$CartId = $(if ($env:ORDERPRO_E2E_CART_ID) { [Guid]$env:ORDERPRO_E2E_CART_ID } else { [Guid]::Empty }),
    [Guid]$PaymentMethodId = $(if ($env:ORDERPRO_E2E_PAYMENT_METHOD_ID) { [Guid]$env:ORDERPRO_E2E_PAYMENT_METHOD_ID } else { [Guid]::Empty }),
    [Guid]$DeliveryMethodId = $(if ($env:ORDERPRO_E2E_DELIVERY_METHOD_ID) { [Guid]$env:ORDERPRO_E2E_DELIVERY_METHOD_ID } else { [Guid]::Empty }),
    [Guid]$VendorId = $(if ($env:ORDERPRO_E2E_VENDOR_ID) { [Guid]$env:ORDERPRO_E2E_VENDOR_ID } else { [Guid]::Empty }),
    [Guid]$VendorBranchId = $(if ($env:ORDERPRO_E2E_VENDOR_BRANCH_ID) { [Guid]$env:ORDERPRO_E2E_VENDOR_BRANCH_ID } else { [Guid]::Empty }),
    [string]$CartRowVersion = $env:ORDERPRO_E2E_CART_ROW_VERSION
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $CartId -eq [Guid]::Empty -or $PaymentMethodId -eq [Guid]::Empty -or $DeliveryMethodId -eq [Guid]::Empty -or [string]::IsNullOrWhiteSpace($CartRowVersion)) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN, CART_ID, CART_ROW_VERSION, PAYMENT_METHOD_ID and DELIVERY_METHOD_ID.'
}
$base = $BaseUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'customer' }
$jobScript = {
    param($Base, $Headers, $Cart, $Payment, $Delivery, $Version, $Vendor, $Branch)
    $body = @{
        paymentMethodId = $Payment
        deliveryMethodId = $Delivery
        cartRowVersion = $Version
        vendorId = $Vendor
        vendorBranchId = $Branch
        idempotencyKey = "qa-concurrent-checkout-$([Guid]::NewGuid().ToString('N'))"
    } | ConvertTo-Json
    try {
        $result = Invoke-RestMethod -Method Post -Uri "$Base/v1/ordering/carts/$Cart/checkout" -Headers $Headers -ContentType 'application/json' -Body $body
        [pscustomobject]@{ Success = $true; Response = $result }
    } catch {
        $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
        $detail = $_.Exception.Message
        if ($_.Exception.Response) {
            try { $detail = [IO.StreamReader]::new($_.Exception.Response.GetResponseStream()).ReadToEnd() } catch { }
        }
        [pscustomobject]@{ Success = $false; Status = $status; Detail = $detail }
    }
}

$jobs = 1..2 | ForEach-Object { Start-Job -ScriptBlock $jobScript -ArgumentList $base, $headers, $CartId, $PaymentMethodId, $DeliveryMethodId, $CartRowVersion, $VendorId, $VendorBranchId }
$results = $jobs | ForEach-Object { Receive-Job -Job $_ -Wait -AutoRemoveJob }
$successes = @($results | Where-Object { $_.Success -eq $true })
$conflicts = @($results | Where-Object { $_.Status -in @(409, 422) })
if ($successes.Count -ne 1 -or $conflicts.Count -ne 1) {
    $statuses = ($results | ForEach-Object { if ($_.Success) { 'success' } else { "$($_.Status):$($_.Detail)" } }) -join ','
    throw "Concurrent checkout invariant failed. Successes=$($successes.Count), conflicts=$($conflicts.Count), outcomes=$statuses."
}
Write-Output 'Ordering concurrency gate passed: exactly one checkout succeeded and one was rejected.'
