using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

internal interface IFinnotechTokenService
{
    Task<Result<string>> GetAccessTokenAsync(CancellationToken cancellationToken);
}

internal sealed class FinnotechTokenService(
    HttpClient client,
    IOptions<FinnotechOptions> options,
    IMemoryCache cache) : IFinnotechTokenService
{
    internal const string CacheKey = "finnotech:client-credential-token";
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<Result<string>> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out CachedToken? cached)
            && cached is not null
            && !string.IsNullOrWhiteSpace(cached.AccessToken)
            && cached.ExpiresAtUtc > DateTime.UtcNow)
        {
            return Result.Success(cached.AccessToken);
        }

        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue(CacheKey, out cached)
                && cached is not null
                && !string.IsNullOrWhiteSpace(cached.AccessToken)
                && cached.ExpiresAtUtc > DateTime.UtcNow)
            {
                return Result.Success(cached.AccessToken);
            }

            FinnotechOptions settings = options.Value;
            if (string.IsNullOrWhiteSpace(settings.ClientId)
                || string.IsNullOrWhiteSpace(settings.ClientSecret)
                || string.IsNullOrWhiteSpace(settings.Nid)
                || string.IsNullOrWhiteSpace(settings.Scopes)
                || !Uri.TryCreate(settings.BaseUrl, UriKind.Absolute, out Uri? baseUri)
                || baseUri.Scheme != Uri.UriSchemeHttps)
            {
                return Result.Failure<string>(ShahkarErrors.Misconfigured);
            }

            if (cached is { RefreshToken: not null }
                && !string.IsNullOrWhiteSpace(cached.RefreshToken))
            {
                Result<CachedToken> refreshed = await RefreshAsync(settings, cached.RefreshToken, cancellationToken);
                if (refreshed.IsSuccess)
                {
                    Store(refreshed.Value, settings.RefreshSkewSeconds);
                    return Result.Success(refreshed.Value.AccessToken);
                }
            }

            Result<CachedToken> issued = await IssueAsync(settings, cancellationToken);
            if (issued.IsFailure)
            {
                return Result.Failure<string>(issued.Error);
            }

            Store(issued.Value, settings.RefreshSkewSeconds);
            return Result.Success(issued.Value.AccessToken);
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<Result<CachedToken>> IssueAsync(
        FinnotechOptions settings,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, settings.TokenPath.TrimStart('/'));
        request.Headers.Authorization = BuildBasicAuth(settings);
        request.Content = JsonContent.Create(new
        {
            grant_type = "client_credentials",
            nid = settings.Nid.Trim(),
            scopes = settings.Scopes.Trim()
        });

        return await SendTokenAsync(request, cancellationToken);
    }

    private async Task<Result<CachedToken>> RefreshAsync(
        FinnotechOptions settings,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, settings.TokenPath.TrimStart('/'));
        request.Headers.Authorization = BuildBasicAuth(settings);
        request.Content = JsonContent.Create(new
        {
            grant_type = "refresh_token",
            token_type = "CLIENT-CREDENTIAL",
            refresh_token = refreshToken
        });

        return await SendTokenAsync(request, cancellationToken);
    }

    private async Task<Result<CachedToken>> SendTokenAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            {
                return Result.Failure<CachedToken>(ShahkarErrors.AuthenticationFailed);
            }

            if (response.StatusCode is System.Net.HttpStatusCode.RequestTimeout or System.Net.HttpStatusCode.GatewayTimeout)
            {
                return Result.Failure<CachedToken>(ShahkarErrors.Timeout);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<CachedToken>(ShahkarErrors.AuthenticationFailed);
            }

            TokenEnvelope? body = await response.Content.ReadFromJsonAsync<TokenEnvelope>(cancellationToken);
            if (body is null
                || !string.Equals(body.Status, "DONE", StringComparison.OrdinalIgnoreCase)
                || body.Result is null
                || string.IsNullOrWhiteSpace(body.Result.Value))
            {
                return Result.Failure<CachedToken>(ShahkarErrors.AuthenticationFailed);
            }

            long lifeMs = body.Result.LifeTime > 0 ? body.Result.LifeTime : 300_000;
            return new CachedToken(
                body.Result.Value,
                body.Result.RefreshToken,
                DateTime.UtcNow.AddMilliseconds(lifeMs));
        }
        catch (HttpRequestException)
        {
            return Result.Failure<CachedToken>(ShahkarErrors.Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<CachedToken>(ShahkarErrors.Timeout);
        }
    }

    private void Store(CachedToken token, int skewSeconds)
    {
        int skew = Math.Clamp(skewSeconds, 0, 3600);
        DateTime expires = token.ExpiresAtUtc.AddSeconds(-skew);
        if (expires <= DateTime.UtcNow)
        {
            expires = DateTime.UtcNow.AddSeconds(30);
        }

        cache.Set(CacheKey, token, expires);
    }

    private static AuthenticationHeaderValue BuildBasicAuth(FinnotechOptions settings)
    {
        string raw = $"{settings.ClientId.Trim()}:{settings.ClientSecret.Trim()}";
        string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
        return new AuthenticationHeaderValue("Basic", encoded);
    }

    internal sealed record CachedToken(string AccessToken, string? RefreshToken, DateTime ExpiresAtUtc);

    private sealed record TokenEnvelope(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("result")] TokenResult? Result);

    private sealed record TokenResult(
        [property: JsonPropertyName("value")] string? Value,
        [property: JsonPropertyName("lifeTime")] long LifeTime,
        [property: JsonPropertyName("refreshToken")] string? RefreshToken);
}
