using System.Net.Http.Headers;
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
        using var request = new HttpRequestMessage(HttpMethod.Get, $"v1/finance/wallets/by-customer/{customerId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        string payload = await response.Content.ReadAsStringAsync(cancellationToken);
        return response.IsSuccessStatusCode
            ? payload
            : Result.Failure<string>(AssistantErrors.ToolDenied);
    }
}
