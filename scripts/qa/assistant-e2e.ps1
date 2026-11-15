[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$CustomerId = $(if ($env:ORDERPRO_E2E_CUSTOMER_ID) { [Guid]$env:ORDERPRO_E2E_CUSTOMER_ID } else { [Guid]::Empty }),
    [Guid]$StoreId = $(if ($env:ORDERPRO_E2E_STORE_ID) { [Guid]$env:ORDERPRO_E2E_STORE_ID } else { [Guid]::Empty }),
    [Guid]$ConversationId = $(if ($env:ORDERPRO_E2E_CONVERSATION_ID) { [Guid]$env:ORDERPRO_E2E_CONVERSATION_ID } else { [Guid]::Empty }),
    [Guid]$ProductId = $(if ($env:ORDERPRO_E2E_PRODUCT_ID) { [Guid]$env:ORDERPRO_E2E_PRODUCT_ID } else { [Guid]::Empty })
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $CustomerId -eq [Guid]::Empty -or $StoreId -eq [Guid]::Empty -or $ProductId -eq [Guid]::Empty) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN, ORDERPRO_E2E_CUSTOMER_ID, ORDERPRO_E2E_STORE_ID and ORDERPRO_E2E_PRODUCT_ID.'
}

$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'customer' }
$base = $BaseUrl.TrimEnd('/')
$script:DbBlocked = [string]::IsNullOrWhiteSpace($env:ORDERPRO_QA_SQL)

function Invoke-Json([string]$Method, [string]$Path, [object]$Body, [hashtable]$ExtraHeaders = @{}) {
    $allHeaders = @{} + $headers
    foreach ($key in $ExtraHeaders.Keys) { $allHeaders[$key] = $ExtraHeaders[$key] }
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $allHeaders; ContentType = 'application/json' }
    if ($null -ne $Body) { $params.Body = ($Body | ConvertTo-Json -Depth 20) }
    Invoke-RestMethod @params
}

function Get-CartBody {
    return Invoke-Json 'GET' "/v1/ordering/carts?storeId=$StoreId" $null
}

function Get-CartCount([object]$Cart) {
    $quantity = 0
    foreach ($cartRow in @($Cart)) {
        foreach ($branch in @($cartRow.vendorBranches)) {
            foreach ($item in @($branch.items)) {
                if ([Guid]$item.product.id -eq $ProductId) {
                    $quantity += [int]$item.quantity
                }
            }
        }
    }
    return $quantity
}

function Invoke-DbScalar([string]$Sql, [hashtable]$Parameters) {
    if ($script:DbBlocked) { return $null }
    $connection = New-Object System.Data.SqlClient.SqlConnection $env:ORDERPRO_QA_SQL
    $connection.Open()
    try {
        $command = $connection.CreateCommand()
        $command.CommandText = $Sql
        foreach ($name in $Parameters.Keys) {
            $value = $Parameters[$name]
            [void]$command.Parameters.AddWithValue("@$name", $(if ($null -eq $value) { [DBNull]::Value } else { $value }))
        }
        return $command.ExecuteScalar()
    } finally {
        $connection.Dispose()
    }
}

function Assert-Step([string]$Name, [object]$Api, [string]$TurnId, [object]$Cart, [int]$MinimumProductHits) {
    if ($null -eq $Api) { throw "$Name API response was empty." }
    $hits = Get-CartCount $Cart
    if ($hits -lt $MinimumProductHits) { throw "$Name cart API does not contain product $ProductId. hits=$hits" }
    if ($script:DbBlocked) {
        Write-Output "$Name API+cart checked. DB BLOCKED: set ORDERPRO_QA_SQL."
        return
    }
    if (-not [string]::IsNullOrWhiteSpace($TurnId)) {
        $status = [string](Invoke-DbScalar 'SELECT Status FROM assistant.AgentTurns WHERE Id = @id' @{ id = $TurnId })
        if ($status -ne 'Completed') { throw "$Name database turn status is '$status'." }
    }
    $rows = [int](Invoke-DbScalar @'
SELECT COALESCE(SUM(item.Quantity), 0)
FROM ordering.CartItems item
INNER JOIN ordering.Carts cart ON cart.Id = item.CartId
WHERE cart.CustomerId = @customerId AND cart.StoreId = @storeId AND item.ProductId = @productId
'@ @{ customerId = $CustomerId; storeId = $StoreId; productId = $ProductId })
    if ($rows -lt $MinimumProductHits) { throw "$Name database cart rows=$rows expected at least $MinimumProductHits." }
    Write-Output "$Name API+database+cart checked."
}

if ($ConversationId -eq [Guid]::Empty) {
    $conversation = Invoke-Json 'POST' '/v1/assistant/conversations' @{ customerId = $CustomerId; storeId = $StoreId }
    $ConversationId = [Guid]$conversation.id
}

$search = Invoke-Json 'POST' '/v1/assistant/messages' @{
    customerId = $CustomerId; storeId = $StoreId; conversationId = $ConversationId
    text = 'محصولات موجود در کاتالوگ را فهرست کن و قیمت و موجودی واقعی آن‌ها را بررسی کن'; idempotencyKey = "qa-search-$([Guid]::NewGuid().ToString('N'))"
}
if ($search.status -ne 'Completed') { throw "Assistant search did not complete: $($search.status)" }

$mobileOpen = Invoke-Json 'POST' '/v1/mobile/assistant/conversations' @{ customerId = $CustomerId; storeId = $StoreId }
$mobileId = [Guid]$mobileOpen.id
if ($mobileId -eq [Guid]::Empty) { throw 'Create mobile conversation returned no id.' }
if (-not $script:DbBlocked) {
    $saved = [int](Invoke-DbScalar 'SELECT COUNT(*) FROM assistant.Conversations WHERE Id = @id' @{ id = $mobileId })
    if ($saved -ne 1) { throw "Mobile conversation $mobileId was not stored." }
}
Write-Output "Create mobile conversation API+database checked."

$cartBefore = Get-CartBody
$beforeHits = Get-CartCount $cartBefore
$hello = Invoke-Json 'POST' '/v1/mobile/assistant/turns' @{
    conversationId = $mobileId; customerId = $CustomerId; storeId = $StoreId
    message = 'سلام'; idempotencyKey = "qa-mobile-hello-$([Guid]::NewGuid().ToString('N'))"
}
if ($hello.status -ne 'Completed') { throw "Mobile send did not complete: $($hello.status)" }
Assert-Step 'Send message' $hello $hello.turnId (Get-CartBody) $beforeHits

$found = Invoke-Json 'POST' '/v1/mobile/assistant/turns' @{
    conversationId = $mobileId; customerId = $CustomerId; storeId = $StoreId
    message = 'محصولات موجود در کاتالوگ را فهرست کن و قیمت و موجودی واقعی آن‌ها را بررسی کن'; idempotencyKey = "qa-mobile-search-$([Guid]::NewGuid().ToString('N'))"
}
if ($found.status -ne 'Completed') { throw "Mobile search did not complete: $($found.status)" }
$searchTools = Invoke-Json 'GET' "/v1/assistant/turns/$($found.turnId)/tools" $null
$searchNames = @($searchTools.tools | ForEach-Object { [string]$_.name })
if ($searchNames -notcontains 'search_products' -and $searchNames -notcontains 'browse_catalog') {
    throw "Mobile search did not call a product tool. tools=$($searchNames -join ',')"
}
Assert-Step 'Search product' $found $found.turnId (Get-CartBody) $beforeHits

$read = Invoke-Json 'POST' '/v1/mobile/assistant/turns' @{
    conversationId = $mobileId; customerId = $CustomerId; storeId = $StoreId
    message = 'سبد خرید من را نشان بده'; idempotencyKey = "qa-mobile-cart-$([Guid]::NewGuid().ToString('N'))"
}
if ($read.status -ne 'Completed' -or [string]$read.reply -notlike '*سبد*') { throw "Mobile cart read failed: $($read.reply)" }
$readTools = Invoke-Json 'GET' "/v1/assistant/turns/$($read.turnId)/tools" $null
$readNames = @($readTools.tools | ForEach-Object { [string]$_.name })
if ($readNames -notcontains 'get_cart') { throw 'Mobile cart read did not call get_cart.' }
Assert-Step 'Read cart' $read $read.turnId (Get-CartBody) $beforeHits

$added = Invoke-Json 'POST' '/v1/mobile/assistant/turns' @{
    conversationId = $mobileId; customerId = $CustomerId; storeId = $StoreId
    message = "محصول $ProductId را یک عدد به سبد اضافه کن"; idempotencyKey = "qa-mobile-add-$([Guid]::NewGuid().ToString('N'))"
}
if ($added.status -ne 'Completed') { throw "Mobile add did not complete: $($added.status) $($added.reply)" }
$after = Get-CartBody
if ((Get-CartCount $after) -le $beforeHits) { throw "Cart API did not gain product $ProductId." }
Assert-Step 'Add product' $added $added.turnId $after ($beforeHits + 1)
Assert-Step 'Verify cart' $after $added.turnId $after ($beforeHits + 1)

if ($script:DbBlocked) { throw 'BLOCKED: set ORDERPRO_QA_SQL so mobile steps can verify the database.' }
Write-Output "Mobile Assistant E2E passed: conversation=$mobileId"
