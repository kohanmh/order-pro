using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

/// <summary>
/// Golrang System (GiveAPI) Shahkar mobile ↔ national-code verifier.
/// </summary>
internal sealed class GolrangShahkarClient(
    HttpClient client,
    IConfiguration configuration,
    IMemoryCache cache) : IShahkarVerifier
{
    private static readonly object TokenCacheKey = new();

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
            return Result.Failure<bool>(ShahkarErrors.Misconfigured);
        }

        try
        {
            Result<string> token = await GetTokenAsync(tokenUrl, customer, password, cancellationToken);
            if (token.IsFailure)
            {
                return Result.Failure<bool>(token.Error);
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, sendUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
            request.Headers.Add("instanceid", instanceId);
            request.Headers.Add("action", action);
            // GiveAPI requires a known content length when forwarding the verification payload.
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(new { mobileNumber = mobile, nationalCode }));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                cache.Remove(TokenCacheKey);
                return Result.Failure<bool>(ShahkarErrors.AccessDenied);
            }

            if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
            {
                return Result.Failure<bool>(ShahkarErrors.Timeout);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<bool>(ShahkarErrors.ProviderError);
            }

            GatewayResponse? reply = await response.Content.ReadFromJsonAsync<GatewayResponse>(cancellationToken);
            if (reply?.Response?.Service?.Data is { IsSuccess: true, Data.Result.IsMatched: bool matched })
            {
                return Result.Success(matched);
            }

            if (reply?.Response?.Service?.Data is { IsSuccess: false })
            {
                return Result.Failure<bool>(ShahkarErrors.VerificationFailed);
            }

            return Result.Failure<bool>(ShahkarErrors.InvalidResponse);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<bool>(ShahkarErrors.Unavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<bool>(ShahkarErrors.InvalidResponse);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<bool>(ShahkarErrors.Timeout);
        }
    }

    private async Task<Result<string>> GetTokenAsync(
        Uri endpoint,
        string customer,
        string password,
        CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(TokenCacheKey, out string? cached) && !string.IsNullOrWhiteSpace(cached))
        {
            return Result.Success(cached);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("cust", customer);
        request.Headers.Add("key", password);
        request.Content = new ByteArrayContent([]);

        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return Result.Failure<string>(ShahkarErrors.AuthenticationFailed);
        }

        if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
        {
            return Result.Failure<string>(ShahkarErrors.Timeout);
        }

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<string>(ShahkarErrors.AuthenticationFailed);
        }

        TokenResponse? reply = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        if (reply is null || !string.Equals(reply.Status, "success", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(reply.Token))
        {
            return Result.Failure<string>(ShahkarErrors.AuthenticationFailed);
        }

        int seconds = configuration.GetValue<int?>("GIVEAPI_TOKEN_CACHE_SECONDS")
            ?? configuration.GetValue("Shahkar:TokenCacheSeconds", 300);
        if (seconds > 0)
        {
            cache.Set(TokenCacheKey, reply.Token, TimeSpan.FromSeconds(seconds));
        }

        return Result.Success(reply.Token);
    }

    private string? ReadSetting(string key, string legacyKey) => (key, legacyKey) switch
    {
        ("Customer", "GIVEAPI_CUSTOMER") => configuration["GIVEAPI_CUSTOMER"] ?? configuration["Shahkar:Customer"],
        ("CustomerKey", "GIVEAPI_CUSTOMER_KEY") => configuration["GIVEAPI_CUSTOMER_KEY"] ?? configuration["Shahkar:CustomerKey"],
        ("InstanceId", "GIVEAPI_INSTANCE_ID") => configuration["GIVEAPI_INSTANCE_ID"] ?? configuration["Shahkar:InstanceId"],
        ("Action", "GIVEAPI_ACTION") => configuration["GIVEAPI_ACTION"] ?? configuration["Shahkar:Action"],
        ("TokenUrl", "GIVEAPI_TOKEN_URL") => configuration["GIVEAPI_TOKEN_URL"] ?? configuration["Shahkar:TokenUrl"],
        ("VerifyUrl", "GIVEAPI_SHAHKAR_URL") => configuration["GIVEAPI_SHAHKAR_URL"] ?? configuration["Shahkar:VerifyUrl"],
        _ => null
    };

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
