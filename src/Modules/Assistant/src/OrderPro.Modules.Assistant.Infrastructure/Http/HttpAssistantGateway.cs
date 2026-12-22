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
        HttpClient client;
        try
        {
            client = httpClientFactory.CreateClient(clientName);
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }

        if (client.BaseAddress is null || !client.BaseAddress.IsAbsoluteUri)
        {
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }

        if (!Uri.TryCreate(path, UriKind.Relative, out _))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (!string.IsNullOrWhiteSpace(bearer))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        try
        {
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            string payload = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode
                ? payload
                : Result.Failure<string>(AssistantErrors.ToolDenied);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<string>(AssistantErrors.ProviderTimeout);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }
    }
}
