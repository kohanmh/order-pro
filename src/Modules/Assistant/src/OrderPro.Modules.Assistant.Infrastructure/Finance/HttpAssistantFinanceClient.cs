using System.Net.Http.Headers;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Finance;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Finance;

internal sealed class AssistantFinanceOptions
{
    public const string SectionName = "Assistant:Finance";
    public string? BaseUrl { get; init; }
}

internal sealed class HttpAssistantFinanceClient(HttpClient httpClient) : IAssistantFinanceClient
{
    public async Task<Result<string>> GetWalletAndCreditAsync(
        string bearer,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        Task<(bool Success, string Payload)> walletTask = GetAsync(
            $"v1/finance/wallet?customerId={customerId:D}", bearer, cancellationToken);
        Task<(bool Success, string Payload)> creditTask = GetAsync(
            $"v1/finance/credit-accounts/{customerId:D}", bearer, cancellationToken);
        await Task.WhenAll(walletTask, creditTask);
        (bool walletSuccess, string wallet) = await walletTask;
        (bool creditSuccess, string credit) = await creditTask;
        if (!walletSuccess && !creditSuccess)
        {
            return Result.Failure<string>(AssistantErrors.ToolDenied);
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            wallet = ReadJson(walletSuccess, wallet),
            credit = ReadJson(creditSuccess, credit)
        });
    }

    private async Task<(bool Success, string Payload)> GetAsync(
        string path,
        string bearer,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        return (response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    private static JsonElement ReadJson(bool success, string payload) =>
        success && !string.IsNullOrWhiteSpace(payload)
            ? JsonSerializer.Deserialize<JsonElement>(payload)
            : JsonSerializer.Deserialize<JsonElement>("null");
}
