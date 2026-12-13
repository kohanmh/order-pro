using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class GiveApiGatewayClient(
    HttpClient client,
    IConfiguration configuration,
    IMemoryCache cache) : IShahkarVerifier
{
    private static readonly object TokenCacheKey = new();
    private static readonly Error Unavailable = Error.Problem(
        "Shahkar.Unavailable", "سرویس استعلام شاهکار در دسترس نیست.");

    public async Task<Result<bool>> VerifyAsync(
        string mobile,
        string nationalCode,
        CancellationToken cancellationToken)
    {
        string? customer = ReadSetting("Customer", "GIVEAPI_CUSTOMER");
        string? password = ReadSetting("CustomerKey", "GIVEAPI_CUSTOMER_KEY");
        string? instanceId = ReadSetting("InstanceId", "GIVEAPI_INSTANCE_ID");
        string? action = ReadSetting("Action", "GIVEAPI_ACTION");
        if (string.IsNullOrWhiteSpace(customer)
            || string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(instanceId)
            || string.IsNullOrWhiteSpace(action)
            || !TryReadEndpoint("TokenUrl", "GIVEAPI_TOKEN_URL", out Uri tokenUrl)
            || !TryReadEndpoint("VerifyUrl", "GIVEAPI_SHAHKAR_URL", out Uri sendUrl)
            || !string.Equals(tokenUrl.Authority, sendUrl.Authority, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<bool>(Unavailable);
        }

        try
        {
            string? token = await GetTokenAsync(tokenUrl, customer, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
            {
                return Result.Failure<bool>(Unavailable);
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, sendUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("instanceid", instanceId);
            request.Headers.Add("action", action);
            // GiveAPI requires a known content length when forwarding the verification payload.
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(new { mobileNumber = mobile, nationalCode }));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                cache.Remove(TokenCacheKey);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<bool>(Unavailable);
            }

            GatewayResponse? reply = await response.Content.ReadFromJsonAsync<GatewayResponse>(cancellationToken);
            if (reply?.Response?.Service?.Data is { IsSuccess: true, Data.Result.IsMatched: bool matched })
            {
                return Result.Success(matched);
            }

            return Result.Failure<bool>(Unavailable);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<bool>(Unavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<bool>(Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<bool>(Unavailable);
        }
    }

    private async Task<string?> GetTokenAsync(
        Uri endpoint,
        string customer,
        string password,
        CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(TokenCacheKey, out string? cached))
        {
            return cached;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("cust", customer);
        request.Headers.Add("key", password);
        request.Content = new ByteArrayContent([]);

        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        TokenResponse? reply = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        if (reply is null || !string.Equals(reply.Status, "success", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(reply.Token))
        {
            return null;
        }

        int seconds = configuration.GetValue<int?>("GIVEAPI_TOKEN_CACHE_SECONDS") ?? configuration.GetValue("Shahkar:TokenCacheSeconds", 300);
        if (seconds > 0)
        {
            cache.Set(TokenCacheKey, reply.Token, TimeSpan.FromSeconds(seconds));
        }

        return reply.Token;
    }

    private string? ReadSetting(string key, string legacyKey) =>
        configuration[legacyKey] ?? configuration[$"Shahkar:{key}"];

    private bool TryReadEndpoint(string key, string legacyKey, out Uri result)
    {
        if (Uri.TryCreate(ReadSetting(key, legacyKey), UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo))
        {
            result = uri;
            return true;
        }

        result = null!;
        return false;
    }

    private sealed record TokenResponse(string? Status, string? Token);
    private sealed record GatewayResponse(GatewayResponseBody? Response);
    private sealed record GatewayResponseBody(GatewayService? Service);
    private sealed record GatewayService(GatewayServiceData? Data);
    private sealed record GatewayServiceData(bool? IsSuccess, GatewayResultData? Data);
    private sealed record GatewayResultData(GatewayResult? Result);
    private sealed record GatewayResult(bool? IsMatched);
}
