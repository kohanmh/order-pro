[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$scriptRoot = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $scriptRoot 'reports' }
$base = $BaseUrl.TrimEnd('/')
$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$prefix = "QA-$stamp"
$manifest = [ordered]@{
    prefix = $prefix
    createdAtUtc = [DateTime]::UtcNow.ToString('o')
    baseUrl = $base
    environment = 'Local QA/Development only'
    entities = [ordered]@{}
    failures = @()
}

if (-not (Test-Path -LiteralPath $OutputDirectory)) { New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null }

function Json([object]$value) { $value | ConvertTo-Json -Depth 30 -Compress }

function ConvertTo-Base64Url([byte[]]$bytes) {
    [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

function New-QAPushKeys {
    # Structurally valid Web Push keys for QA fixture validation only.
    # They are not production credentials and are paired with qa.invalid.
    $p256dh = New-Object byte[] 65
    $p256dh[0] = 4
    for ($index = 1; $index -lt 65; $index++) {
        $p256dh[$index] = [byte](($index * 3) % 256)
    }

    $auth = New-Object byte[] 16
    for ($index = 0; $index -lt 16; $index++) {
        $auth[$index] = [byte](($index * 7 + 11) % 256)
    }

    return [pscustomobject]@{
        P256dh = ConvertTo-Base64Url $p256dh
        Auth = ConvertTo-Base64Url $auth
    }
}

function Invoke-Api([string]$Name, [string]$Method, [string]$Path, [hashtable]$Headers, [object]$Body = $null) {
    try {
        $params = @{ UseBasicParsing = $true; Method = $Method; Uri = "$base$Path"; Headers = $Headers; TimeoutSec = 30; ContentType = 'application/json' }
        if ($null -ne $Body) { $params.Body = Json $Body }
        $response = Invoke-WebRequest @params
        $value = $null
        if (-not [string]::IsNullOrWhiteSpace($response.Content)) {
            try { $value = $response.Content | ConvertFrom-Json } catch { $value = $response.Content }
        }
        return [pscustomobject]@{ Ok = $true; Status = [int]$response.StatusCode; Value = $value; Error = $null }
    } catch {
        $status = 0
        $errorBody = $_.Exception.Message
        if ($_.Exception.Response) {
            $status = [int]$_.Exception.Response.StatusCode
            try {
                $reader = [IO.StreamReader]::new($_.Exception.Response.GetResponseStream())
                $errorBody = $reader.ReadToEnd(); $reader.Dispose()
            } catch { }
        }
        $manifest.failures += [ordered]@{ name = $Name; method = $Method; path = $Path; status = $status; error = $errorBody }
        Write-Warning "$Name failed: HTTP $status $errorBody"
        return [pscustomobject]@{ Ok = $false; Status = $status; Value = $null; Error = $errorBody }
    }
}

function IdOf([object]$value) {
    if ($null -eq $value) { return [Guid]::Empty }
    if ($value -is [Guid]) { return $value }
    if ($value -is [string]) {
        try { return [Guid]$value } catch { }
    }
    foreach ($name in @('id','Id','orderId','OrderId','invoiceId','InvoiceId','accountId','AccountId')) {
        if ($value.PSObject.Properties.Name -contains $name) {
            try { return [Guid]$value.$name } catch { }
        }
    }
    if ($value.data) { return IdOf $value.data }
    if ($value.result) { return IdOf $value.result }
    return [Guid]::Empty
}

function FirstValue([object]$value, [string[]]$names) {
    if ($null -eq $value) { return $null }
    foreach ($name in $names) {
        if ($value.PSObject.Properties.Name -contains $name -and $null -ne $value.$name) { return $value.$name }
    }
    foreach ($child in @('data','result','cart','checkout','order')) {
        if ($value.PSObject.Properties.Name -contains $child) {
            $found = FirstValue $value.$child $names
            if ($null -ne $found) { return $found }
        }
    }
    return $null
}

function Login([string]$clientId, [string]$username, [string]$password) {
    $result = Invoke-Api "login-$clientId" 'POST' '/v1/auth/login' @{ clientId = $clientId } @{ username = $username; password = $password }
    if (-not $result.Ok) { return $null }
    foreach ($name in @('accessToken','AccessToken','token')) {
        if ($result.Value.PSObject.Properties.Name -contains $name -and $result.Value.$name) { return $result.Value.$name }
    }
    if ($result.Value.data) { return Login-Token $result.Value.data }
    return $null
}

function Login-Token([object]$value) {
    foreach ($name in @('accessToken','AccessToken','token')) {
        if ($value.PSObject.Properties.Name -contains $name -and $value.$name) { return $value.$name }
    }
    return $null
}

function Add-Entity([string]$name, [Guid]$id, [string]$type, [object]$extra = $null) {
    $entry = [ordered]@{ type = $type; id = $id.ToString('D'); createdAtUtc = [DateTime]::UtcNow.ToString('o') }
    if ($null -ne $extra) { $entry.details = $extra }
    $manifest.entities[$name] = $entry
    return $id
}

$adminUser = $env:ORDERPRO_QA_ADMIN_USERNAME
$adminPassword = $env:ORDERPRO_QA_ADMIN_PASSWORD
if ([string]::IsNullOrWhiteSpace($adminUser) -or [string]::IsNullOrWhiteSpace($adminPassword)) {
    throw 'Set ORDERPRO_QA_ADMIN_USERNAME and ORDERPRO_QA_ADMIN_PASSWORD in the process environment. Secrets are never written to the manifest.'
}

$adminToken = Login 'admin' $adminUser $adminPassword
if ([string]::IsNullOrWhiteSpace($adminToken)) { throw 'QA admin login failed.' }
$adminHeaders = @{ Authorization = "Bearer $adminToken"; clientId = 'admin' }

function New-QAUser([string]$kind, [int[]]$roleIds, [string]$clientId) {
    $email = ("qa.$($kind.ToLowerInvariant()).$stamp@example.com")
    $password = "Qa!$stamp`x"
    $mobile = '09' + (Get-Random -Minimum 100000000 -Maximum 999999999)
    $created = Invoke-Api "user-$kind" 'POST' '/v1/users' $adminHeaders @{ firstName = 'QA'; lastName = $kind; email = $email; mobile = $mobile; password = $password; confirmPassword = $password }
    if (-not $created.Ok) { return $null }
    $id = IdOf $created.Value
    if ($id -ne [Guid]::Empty -and $roleIds.Count -gt 0) {
        Invoke-Api "roles-$kind" 'POST' "/v1/users/$id/roles" $adminHeaders @{ roleIds = $roleIds } | Out-Null
    }
    if ($id -ne [Guid]::Empty) {
        Invoke-Api "activate-$kind" 'PATCH' "/v1/users/$id/status" $adminHeaders @{ status = 1 } | Out-Null
    }
    if ($id -ne [Guid]::Empty) { Add-Entity "user-$kind" $id 'Identity.User' @{ email = $email; mobile = $mobile; clientId = $clientId } | Out-Null }
    $token = Login $clientId $email $password
    [pscustomobject]@{ Id = $id; Email = $email; Password = $password; Mobile = $mobile; Token = $token }
}

# Customer mobile users do not receive an Admin role. Their mobile APIs use
# authenticated-user policies and must not inherit administrative permissions.
$customerUser = New-QAUser 'Customer' @() 'customer'
$raceCustomerUser = New-QAUser 'CustomerRace' @() 'customer'
$visitorUser = New-QAUser 'Visitor' @(27) 'sales'
$driverUser = New-QAUser 'Driver' @(26) 'driver'
# Super User is the QA-only privileged principal used to validate admin gates.
$qaAdminUser = New-QAUser 'Admin' @(1) 'admin'
$customerHeaders = if ($customerUser -and $customerUser.Token) { @{ Authorization = "Bearer $($customerUser.Token)"; clientId = 'customer' } } else { $null }
$raceCustomerHeaders = if ($raceCustomerUser -and $raceCustomerUser.Token) { @{ Authorization = "Bearer $($raceCustomerUser.Token)"; clientId = 'customer' } } else { $null }

$customer = Invoke-Api 'customer' 'POST' '/v1/customers' $adminHeaders @{
    code = "$prefix-CUSTOMER"; name = "$prefix Customer"; idempotencyKey = "$prefix-customer"; firstName = 'QA'; lastName = 'Customer'; phone = $customerUser.Mobile; creditLimit = 100000000; isActive = $true; outSourceID = $prefix; outSourceStatusID = 'QA'
}
$customerId = IdOf $customer.Value
if ($customerId -ne [Guid]::Empty) { Add-Entity 'customer' $customerId 'Customers.Customer' | Out-Null }

$raceCustomer = Invoke-Api 'race-customer' 'POST' '/v1/customers' $adminHeaders @{
    code = "$prefix-RACE-CUSTOMER"; name = "$prefix Race Customer"; idempotencyKey = "$prefix-race-customer"; firstName = 'QA'; lastName = 'Race'; phone = $raceCustomerUser.Mobile; creditLimit = 100000000; isActive = $true; outSourceID = "$prefix-RACE"; outSourceStatusID = 'QA'
}
$raceCustomerId = IdOf $raceCustomer.Value
if ($raceCustomerId -ne [Guid]::Empty) { Add-Entity 'raceCustomer' $raceCustomerId 'Customers.Customer' | Out-Null }

# User registration publishes a UserRegistered event that creates the linked
# customer record. Prefer that identity-linked record for all subsequent QA
# data; the admin-created record above remains only as a labelled fallback.
if ($customerHeaders) {
    $linkedCustomer = Invoke-Api 'customer-me' 'GET' '/v1/me/customers' $customerHeaders
    $linkedCustomerId = IdOf $linkedCustomer.Value
    if ($linkedCustomerId -ne [Guid]::Empty) {
        $customerId = $linkedCustomerId
        Add-Entity 'customer' $customerId 'Customers.Customer' @{ identityLinked = $true } | Out-Null
    }
}
if ($raceCustomerHeaders) {
    $linkedRaceCustomer = Invoke-Api 'race-customer-me' 'GET' '/v1/me/customers' $raceCustomerHeaders
    $linkedRaceCustomerId = IdOf $linkedRaceCustomer.Value
    if ($linkedRaceCustomerId -ne [Guid]::Empty) {
        $raceCustomerId = $linkedRaceCustomerId
        Add-Entity 'raceCustomer' $raceCustomerId 'Customers.Customer' @{ identityLinked = $true } | Out-Null
    }
}

$vendor = Invoke-Api 'vendor' 'POST' '/v1/pricing/admin/vendors' $adminHeaders @{ name = "$prefix Vendor"; code = "$prefix-VENDOR"; idempotencyKey = "$prefix-vendor"; isActive = $true }
$vendorId = IdOf $vendor.Value
if ($vendorId -ne [Guid]::Empty) { Add-Entity 'vendor' $vendorId 'Pricing.Vendor' | Out-Null }

$vendorBranch = Invoke-Api 'vendor-branch' 'POST' '/v1/pricing/admin/branches' $adminHeaders @{ vendorId = $vendorId; name = "$prefix Branch"; code = "$prefix-BRANCH"; idempotencyKey = "$prefix-branch"; isActive = $true }
$vendorBranchId = IdOf $vendorBranch.Value
if ($vendorBranchId -ne [Guid]::Empty) { Add-Entity 'vendorBranch' $vendorBranchId 'Pricing.VendorBranch' | Out-Null }

$category = Invoke-Api 'category' 'POST' '/v1/catalog/admin/categories' $adminHeaders @{
    name = "$prefix Category"; slug = $prefix.ToLowerInvariant(); sortOrder = 0; isActive = $true; idempotencyKey = "$prefix-category"
}
$categoryId = IdOf $category.Value
if ($categoryId -ne [Guid]::Empty) { Add-Entity 'category' $categoryId 'Catalog.Category' | Out-Null }

$product = Invoke-Api 'product' 'POST' '/v1/catalog/admin/products' $adminHeaders @{
    name = "$prefix Product"; slug = $prefix.ToLowerInvariant(); sku = "$prefix-SKU"; barcode = "QA$stamp"; unit = 'piece'; minOrderQuantity = 1; maxOrderQuantity = 100; packSize = 1; piecesPerCarton = 1; price = 1000000; isActive = $true; isFeatured = $false; sortOrder = 0; categoryIds = @($categoryId); idempotencyKey = "$prefix-product"
}
$productId = IdOf $product.Value
if ($productId -ne [Guid]::Empty) { Add-Entity 'product' $productId 'Catalog.Product' | Out-Null }

$vendorProduct = Invoke-Api 'vendor-product' 'POST' '/v1/pricing/admin/vendor-products' $adminHeaders @{ vendorId = $vendorId; vendorBranchId = $vendorBranchId; productId = $productId; vendorSku = "$prefix-VSKU"; minimumQuantity = 1; isActive = $true; idempotencyKey = "$prefix-vendor-product" }
$vendorProductId = IdOf $vendorProduct.Value
if ($vendorProductId -ne [Guid]::Empty) { Add-Entity 'vendorProduct' $vendorProductId 'Pricing.VendorProduct' | Out-Null }

$store = Invoke-Api 'store' 'POST' '/v1/stores' $adminHeaders @{ customerId = $customerId; name = "$prefix Store"; code = "$prefix-STORE"; idempotencyKey = "$prefix-store"; address = 'QA only'; isActive = $true }
$storeId = IdOf $store.Value
if ($storeId -ne [Guid]::Empty) { Add-Entity 'store' $storeId 'Customers.Store' | Out-Null }

$raceStore = Invoke-Api 'race-store' 'POST' '/v1/stores' $adminHeaders @{ customerId = $raceCustomerId; name = "$prefix Race Store"; code = "$prefix-RACE-STORE"; idempotencyKey = "$prefix-race-store"; address = 'QA only'; isActive = $true }
$raceStoreId = IdOf $raceStore.Value
if ($raceStoreId -ne [Guid]::Empty) { Add-Entity 'raceStore' $raceStoreId 'Customers.Store' | Out-Null }

if ($storeId -ne [Guid]::Empty -and $vendorId -ne [Guid]::Empty -and $vendorBranchId -ne [Guid]::Empty) {
    Invoke-Api 'store-vendor-branch' 'POST' "/v1/stores/$storeId/vendor-branches" $adminHeaders @{ vendorId = $vendorId; vendorBranchId = $vendorBranchId; actualBranchVendorId = $vendorId; idempotencyKey = "$prefix-store-map" } | Out-Null
}
if ($customerUser -and $customerId -ne [Guid]::Empty) {
    Invoke-Api 'customer-access' 'POST' '/v1/customer-access-grants' $adminHeaders @{ userId = $customerUser.Id; assignments = @(@{ customerId = $customerId; storeIds = @($storeId) }) } | Out-Null
}
if ($raceCustomerUser -and $raceCustomerId -ne [Guid]::Empty -and $raceStoreId -ne [Guid]::Empty) {
    Invoke-Api 'race-customer-access' 'POST' '/v1/customer-access-grants' $adminHeaders @{ userId = $raceCustomerUser.Id; assignments = @(@{ customerId = $raceCustomerId; storeIds = @($raceStoreId) }) } | Out-Null
}
if ($customerUser -and $customerId -ne [Guid]::Empty -and $storeId -ne [Guid]::Empty) {
    Invoke-Api 'store-access' 'POST' '/v1/store-access-grants' $adminHeaders @{ userId = $customerUser.Id; customerId = $customerId; storeId = $storeId } | Out-Null
}

$payment = Invoke-Api 'payment-method' 'POST' '/v1/ordering/admin/methods/payment' $adminHeaders @{ code = "$prefix-PAY"; name = 'QA Sandbox Payment'; description = 'QA only'; sortOrder = 1; isDefault = $true; isActive = $true; usesCustomerCredit = $false; usesWallet = $false; idempotencyKey = "$prefix-payment" }
$paymentId = IdOf $payment.Value
if ($paymentId -ne [Guid]::Empty) { Add-Entity 'paymentMethod' $paymentId 'Ordering.PaymentMethod' | Out-Null }
$delivery = Invoke-Api 'delivery-method' 'POST' '/v1/ordering/admin/methods/delivery' $adminHeaders @{ code = "$prefix-DELIVERY"; name = 'QA Sandbox Delivery'; description = 'QA only'; sortOrder = 1; isDefault = $true; isActive = $true; usesCustomerCredit = $false; usesWallet = $false; idempotencyKey = "$prefix-delivery" }
$deliveryId = IdOf $delivery.Value
if ($deliveryId -ne [Guid]::Empty) { Add-Entity 'deliveryMethod' $deliveryId 'Ordering.DeliveryMethod' | Out-Null }

$warehouse = Invoke-Api 'warehouse' 'POST' '/v1/inventory/admin/warehouses' $adminHeaders @{ name = "$prefix Warehouse"; code = "$prefix-WH"; vendorBranchId = $vendorBranchId }
$warehouseId = IdOf $warehouse.Value
if ($warehouseId -ne [Guid]::Empty) { Add-Entity 'warehouse' $warehouseId 'Inventory.Warehouse' | Out-Null }
if ($warehouseId -ne [Guid]::Empty -and $productId -ne [Guid]::Empty) {
    $stock = Invoke-Api 'stock' 'POST' '/v1/inventory/admin/stocks' $adminHeaders @{ productId = $productId; warehouseId = $warehouseId; openingQuantity = 100; quarantinedQuantity = 0; idempotencyKey = "$prefix-stock"; correlationId = [Guid]::NewGuid() }
    $stockId = IdOf $stock.Value
    if ($stockId -ne [Guid]::Empty) { Add-Entity 'stock' $stockId 'Inventory.Stock' | Out-Null }
}

if ($customerHeaders -and $customerId -ne [Guid]::Empty -and $storeId -ne [Guid]::Empty) {
    $cart = Invoke-Api 'cart' 'POST' '/v1/ordering/carts/' $customerHeaders @{ customerId = $customerId; storeId = $storeId; idempotencyKey = "$prefix-cart" }
    $cartId = IdOf $cart.Value
    if ($cartId -ne [Guid]::Empty) {
        Add-Entity 'cart' $cartId 'Ordering.Cart' | Out-Null
        if ($vendorProductId -ne [Guid]::Empty) { Invoke-Api 'cart-item' 'POST' "/v1/ordering/carts/$cartId/items" $customerHeaders @{ vendorProductId = $vendorProductId; quantity = 1; idempotencyKey = "$prefix-cart-item" } | Out-Null }
        $cartRead = Invoke-Api 'cart-read' 'GET' "/v1/ordering/carts/$cartId" $customerHeaders
        $cartRowVersion = FirstValue $cartRead.Value @('rowVersion','RowVersion')
        if ($paymentId -ne [Guid]::Empty -and $deliveryId -ne [Guid]::Empty -and -not [string]::IsNullOrWhiteSpace([string]$cartRowVersion)) {
            $checkout = Invoke-Api 'checkout' 'POST' "/v1/ordering/carts/$cartId/checkout" $customerHeaders @{ paymentMethodId = $paymentId; deliveryMethodId = $deliveryId; vendorId = $vendorId; vendorBranchId = $vendorBranchId; cartRowVersion = $cartRowVersion; idempotencyKey = "$prefix-checkout"; notes = 'QA fixture' }
            $orderId = IdOf $checkout.Value
            if ($orderId -ne [Guid]::Empty) {
                Add-Entity 'order' $orderId 'Ordering.Order' | Out-Null
                $invoiceId = IdOf ([pscustomobject]@{ id = (FirstValue $checkout.Value @('invoiceId','InvoiceId')) })
                if ($invoiceId -eq [Guid]::Empty) {
                    $invoice = Invoke-Api 'invoice' 'POST' '/v1/finance/invoices' $adminHeaders @{ customerId = $customerId; orderId = $orderId; currency = 'IRR'; lines = @(@{ productId = $productId; quantity = 1; unitPriceMinorUnits = 1000000 }); idempotencyKey = "$prefix-invoice" }
                    $invoiceId = IdOf $invoice.Value
                }
                if ($invoiceId -ne [Guid]::Empty) { Add-Entity 'invoice' $invoiceId 'Finance.Invoice' | Out-Null }
            }
        }
    }
}

$creditAccount = Invoke-Api 'credit-account' 'POST' '/v1/finance/credit-accounts' $adminHeaders @{ customerId = $customerId; limitMinorUnits = 100000000; idempotencyKey = "$prefix-credit-account" }
$creditAccountId = IdOf $creditAccount.Value
if ($creditAccountId -ne [Guid]::Empty) { Add-Entity 'creditAccount' $creditAccountId 'Finance.CreditAccount' | Out-Null }

$now = [DateTime]::UtcNow
$promotion = Invoke-Api 'promotion' 'POST' '/v1/engagement/admin/promotions' $adminHeaders @{ code = "$prefix-PROMO"; valueKind = 'Percent'; value = 10; minimumAmount = 0; usageLimit = 10; budget = 10000000; startsAtUtc = $now.AddMinutes(-5).ToString('o'); endsAtUtc = $now.AddDays(7).ToString('o'); isActive = $true; idempotencyKey = "$prefix-promotion" }
$promotionId = IdOf $promotion.Value
if ($promotionId -ne [Guid]::Empty) { Add-Entity 'promotion' $promotionId 'Engagement.Promotion' | Out-Null }

$discount = Invoke-Api 'discount' 'POST' '/v1/engagement/admin/discounts' $adminHeaders @{ name = "$prefix Discount"; code = "$prefix-DISCOUNT"; category = 'Cart'; valueKind = 'Percent'; value = 10; minimumCartAmount = 0; maximumDiscountAmount = 1000000; minimumQuantity = 1; isExclusive = $false; requiresCode = $false; priority = 1; usageLimit = 10; maximumDiscountedQuantity = 0; quantityUnit = 'Piece'; startsAtUtc = $now.AddMinutes(-5).ToString('o'); endsAtUtc = $now.AddDays(7).ToString('o'); isActive = $true; idempotencyKey = "$prefix-discount"; customerIds = @($customerId) }
$discountId = IdOf $discount.Value
if ($discountId -ne [Guid]::Empty) { Add-Entity 'discount' $discountId 'Engagement.Discount' | Out-Null }

$segment = Invoke-Api 'segment' 'POST' '/v1/intelligence/admin/segments' $adminHeaders @{ name = "$prefix Segment"; ruleJson = '{"logic":"and","rules":[]}' ; version = 1; description = 'QA fixture' }
$segmentId = IdOf $segment.Value
if ($segmentId -ne [Guid]::Empty) { Add-Entity 'segment' $segmentId 'MarketingIntel.Segment' | Out-Null }
$journey = Invoke-Api 'journey' 'POST' '/v1/intelligence/admin/automation/journeys' $adminHeaders @{ name = "$prefix Journey"; configJson = '{"steps":[]}' }
$journeyId = IdOf $journey.Value
if ($journeyId -ne [Guid]::Empty) { Add-Entity 'journey' $journeyId 'MarketingIntel.Journey' | Out-Null }
$campaign = Invoke-Api 'campaign' 'POST' '/v1/intelligence/admin/automation/campaigns' $adminHeaders @{ title = "$prefix Campaign"; objective = 'QA'; channel = 'Push'; segmentId = $segmentId; controlRate = 0.1; variantBRate = 0.1; frequencyCapCount = 1; frequencyCapHours = 24; messageTitle = 'QA'; messageBody = 'QA fixture'; budgetLimit = 1000000; costPerMessage = 1; conversionWindowDays = 14; scenarioType = 'QA' }
$campaignId = IdOf $campaign.Value
if ($campaignId -ne [Guid]::Empty) { Add-Entity 'campaign' $campaignId 'MarketingIntel.Campaign' | Out-Null }

$salesRoute = Invoke-Api 'sales-route' 'POST' '/v1/fieldsales/routes' $adminHeaders @{ name = "$prefix Sales Route"; code = "$prefix-ROUTE"; isActive = $true }
$salesRouteId = IdOf $salesRoute.Value
if ($salesRouteId -ne [Guid]::Empty) { Add-Entity 'salesRoute' $salesRouteId 'FieldSales.SalesRoute' | Out-Null }
if ($visitorUser -and $vendorBranchId -ne [Guid]::Empty) {
    $visitorProfile = Invoke-Api 'visitor-profile' 'POST' '/v1/fieldsales/admin/profiles' $adminHeaders @{ userId = $visitorUser.Id; code = "$prefix-VISITOR"; vendorBranchId = $vendorBranchId; isActive = $true }
    $visitorProfileId = IdOf $visitorProfile.Value
    if ($visitorProfileId -ne [Guid]::Empty) { Add-Entity 'visitorProfile' $visitorProfileId 'FieldSales.VisitorProfile' | Out-Null }
    if ($salesRouteId -ne [Guid]::Empty -and $storeId -ne [Guid]::Empty) {
        $routeStore = Invoke-Api 'route-store' 'POST' '/v1/fieldsales/admin/route-stores' $adminHeaders @{ routeId = $salesRouteId; storeId = $storeId; customerId = $customerId; sequence = 1; latitude = 35.6892; longitude = 51.3890; qrCode = "$prefix-ROUTE-STORE"; isActive = $true; storeIsActive = $true }
        $routeStoreId = IdOf $routeStore.Value
        if ($routeStoreId -ne [Guid]::Empty) { Add-Entity 'routeStore' $routeStoreId 'FieldSales.RouteStore' | Out-Null }
        $visit = Invoke-Api 'visit' 'POST' '/v1/fieldsales/admin/visits' $adminHeaders @{ visitorId = $visitorProfileId; routeId = $salesRouteId; storeId = $storeId; visitDate = ([DateTime]::UtcNow.Date.ToString('yyyy-MM-dd')) }
        $visitId = IdOf $visit.Value
        if ($visitId -ne [Guid]::Empty) { Add-Entity 'visit' $visitId 'FieldSales.Visit' | Out-Null }
    }
}

if ($customerUser -and $customerUser.Token) {
    $pushKeys = New-QAPushKeys
    $push = Invoke-Api 'push-subscription' 'POST' '/v1/identity/push-subscriptions' @{ Authorization = "Bearer $($customerUser.Token)"; clientId = 'customer' } @{ endpoint = "https://qa.invalid/$prefix"; p256dh = $pushKeys.P256dh; auth = $pushKeys.Auth }
    $pushId = IdOf $push.Value
    if ($pushId -ne [Guid]::Empty) { Add-Entity 'deviceToken' $pushId 'Identity.PushSubscription' | Out-Null }
}

$manifest.entities['invalidCoupon'] = [ordered]@{ type = 'Engagement.InvalidCoupon'; id = "$prefix-INVALID-COUPON"; createdAtUtc = [DateTime]::UtcNow.ToString('o'); details = @{ expectedValidation = 'invalid_or_expired' } }
$expiredPromotion = Invoke-Api 'expired-promotion' 'POST' '/v1/engagement/admin/promotions' $adminHeaders @{ code = "$prefix-EXPIRED"; valueKind = 'Percent'; value = 20; minimumAmount = 0; usageLimit = 1; budget = 1000000; startsAtUtc = $now.AddDays(-7).ToString('o'); endsAtUtc = $now.AddMinutes(-1).ToString('o'); isActive = $true; idempotencyKey = "$prefix-expired-promotion" }
$expiredPromotionId = IdOf $expiredPromotion.Value
if ($expiredPromotionId -ne [Guid]::Empty) { Add-Entity 'expiredPromotion' $expiredPromotionId 'Engagement.Promotion' | Out-Null }
$quotaPromotion = Invoke-Api 'quota-promotion' 'POST' '/v1/engagement/admin/promotions' $adminHeaders @{ code = "$prefix-QUOTA"; valueKind = 'Percent'; value = 5; minimumAmount = 0; usageLimit = 1; budget = 1000000; startsAtUtc = $now.AddMinutes(-5).ToString('o'); endsAtUtc = $now.AddDays(1).ToString('o'); isActive = $true; idempotencyKey = "$prefix-quota-promotion" }
$quotaPromotionId = IdOf $quotaPromotion.Value
if ($quotaPromotionId -ne [Guid]::Empty) { Add-Entity 'quotaPromotion' $quotaPromotionId 'Engagement.Promotion' @{ raceCustomers = @($customerId.ToString('D'), $raceCustomerId.ToString('D')); expectedQuota = 1 } | Out-Null }

$manifestPath = Join-Path $OutputDirectory "qa-fixtures-$stamp.json"
$manifest | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $manifestPath -Encoding utf8
Write-Output "Manifest: $manifestPath"
Write-Output ("Created entities: " + $manifest.entities.Count)
Write-Output ("Failures: " + $manifest.failures.Count)
if ($manifest.failures.Count -gt 0) { exit 2 }
