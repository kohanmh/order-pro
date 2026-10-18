using System.Net.Http.Headers;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Http;

internal sealed class HttpAssistantGateway(IHttpClientFactory httpClientFactory) : IAssistantHttpGateway
{
    public async Task<Result<string>> SendAsync(
        string clientName,
        string method,
        string path,
        string bearer,
        string? jsonBody,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(clientName);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (!string.IsNullOrWhiteSpace(bearer))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
        string payload = await response.Content.ReadAsStringAsync(cancellationToken);
        return response.IsSuccessStatusCode
            ? payload
            : Result.Failure<string>(AssistantErrors.ToolDenied);
    }
}
