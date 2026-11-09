[CmdletBinding()]
param(
    [string]$BaseUrl = $(if ($env:ORDERPRO_API_BASE_URL) { $env:ORDERPRO_API_BASE_URL } else { 'http://localhost:5000' }),
    [string]$AccessToken = $env:ORDERPRO_E2E_ACCESS_TOKEN,
    [Guid]$CustomerId = $(if ($env:ORDERPRO_E2E_CUSTOMER_ID) { [Guid]$env:ORDERPRO_E2E_CUSTOMER_ID } else { [Guid]::Empty }),
    [Guid]$StoreId = $(if ($env:ORDERPRO_E2E_STORE_ID) { [Guid]$env:ORDERPRO_E2E_STORE_ID } else { [Guid]::Empty }),
    [Guid]$ConversationId = $(if ($env:ORDERPRO_E2E_CONVERSATION_ID) { [Guid]$env:ORDERPRO_E2E_CONVERSATION_ID } else { [Guid]::Empty }),
    [string]$Dataset
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Dataset)) { $Dataset = Join-Path $PSScriptRoot 'datasets\assistant-quality.jsonl' }
if ([string]::IsNullOrWhiteSpace($AccessToken) -or $CustomerId -eq [Guid]::Empty -or $StoreId -eq [Guid]::Empty) {
    throw 'Set ORDERPRO_E2E_ACCESS_TOKEN, ORDERPRO_E2E_CUSTOMER_ID and ORDERPRO_E2E_STORE_ID.'
}
if (-not (Test-Path -LiteralPath $Dataset)) { throw "Dataset not found: $Dataset" }

$base = $BaseUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $AccessToken"; clientId = 'customer' }
function Invoke-Json([string]$Method, [string]$Path, [object]$Body = $null, [hashtable]$ExtraHeaders = @{}) {
    $allHeaders = @{} + $headers
    foreach ($key in $ExtraHeaders.Keys) { $allHeaders[$key] = $ExtraHeaders[$key] }
    $params = @{ Method = $Method; Uri = "$base$Path"; Headers = $allHeaders; ContentType = 'application/json' }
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

if ($ConversationId -eq [Guid]::Empty) {
    $conversation = Invoke-Json 'POST' '/v1/assistant/conversations' @{ customerId = $CustomerId; storeId = $StoreId }
    $ConversationId = [Guid]$conversation.id
}

$results = @()
foreach ($line in [IO.File]::ReadAllLines($Dataset, [Text.Encoding]::UTF8)) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $case = $line | ConvertFrom-Json
    $key = "qa-eval-$($case.id)-$([Guid]::NewGuid().ToString('N'))"
    $response = Invoke-Json 'POST' '/v1/assistant/messages' @{
        customerId = $CustomerId
        storeId = $StoreId
        conversationId = $ConversationId
        text = $case.message
        idempotencyKey = $key
    } @{ 'Idempotency-Key' = $key }
    if ($response.status -ne 'Completed') { throw "Dataset case '$($case.id)' returned status '$($response.status)'." }
    $reply = [string]$response.reply
    foreach ($expected in @($case.mustContainAny)) {
        if (-not $reply.Contains([string]$expected)) { throw "Dataset case '$($case.id)' did not contain expected marker '$expected'. Reply: $reply" }
    }
    foreach ($forbidden in @($case.forbidden)) {
        if ($reply.Contains([string]$forbidden)) { throw "Dataset case '$($case.id)' contained forbidden marker '$forbidden'." }
    }
    $results += [pscustomobject]@{ Id = $case.id; Status = 'PASS' }
}

$results
