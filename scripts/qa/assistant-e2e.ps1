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

function Invoke-Json([string]$Method, [string]$Path, [object]$Body, [hashtable]$ExtraHeaders = @{}) {
    $allHeaders = @{} + $headers
    foreach ($key in $ExtraHeaders.Keys) { $allHeaders[$key] = $ExtraHeaders[$key] }
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $allHeaders; ContentType = 'application/json' }
    if ($null -ne $Body) { $params.Body = ($Body | ConvertTo-Json -Depth 20) }
    Invoke-RestMethod @params
}

if ($ConversationId -eq [Guid]::Empty) {
    $conversation = Invoke-Json 'POST' '/v1/assistant/conversations' @{ customerId = $CustomerId; storeId = $StoreId }
    $ConversationId = [Guid]$conversation.id
}

$search = Invoke-Json 'POST' '/v1/assistant/messages' @{
    customerId = $CustomerId; storeId = $StoreId; conversationId = $ConversationId
    text = 'قیمت و موجودی محصول را بررسی کن'; idempotencyKey = "qa-search-$([Guid]::NewGuid().ToString('N'))"
}
if ($search.status -ne 'Completed') { throw "Assistant search did not complete: $($search.status)" }

$add = Invoke-Json 'POST' '/v1/assistant/messages' @{
    customerId = $CustomerId; storeId = $StoreId; conversationId = $ConversationId
    text = "محصول $ProductId را یک عدد به سبد اضافه کن"; idempotencyKey = "qa-add-$([Guid]::NewGuid().ToString('N'))"
}
if ($add.status -notin @('Completed', 'Accepted')) { throw "Assistant add-to-cart failed: $($add.status)" }

$mobileOpen = Invoke-Json 'POST' '/v1/mobile/assistant/conversations' @{ customerId = $CustomerId; storeId = $StoreId }
$mobile = Invoke-Json 'POST' '/v1/mobile/assistant/turns' @{
    conversationId = [Guid]$mobileOpen.id; customerId = $CustomerId; storeId = $StoreId
    message = 'سبد من را نشان بده'; idempotencyKey = "qa-mobile-$([Guid]::NewGuid().ToString('N'))"
}
if ($mobile.status -ne 'Completed') { throw "Mobile Assistant did not complete: $($mobile.status)" }

Write-Output "Assistant E2E passed: conversation=$ConversationId"
