using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

internal sealed class FinnotechShahkarClient(
    HttpClient client,
    IFinnotechTokenService tokens,
    IOptions<FinnotechOptions> options) : IShahkarVerifier
{
    public async Task<Result<bool>> VerifyAsync(
        string mobile,
        string nationalCode,
        CancellationToken cancellationToken)
    {
        FinnotechOptions settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ClientId))
        {
            return Result.Failure<bool>(ShahkarErrors.Misconfigured);
        }

        Result<string> token = await tokens.GetAccessTokenAsync(cancellationToken);
        if (token.IsFailure)
        {
            return Result.Failure<bool>(token.Error);
        }

        string trackId = Guid.NewGuid().ToString("N");
        string path =
            $"facility/v2/clients/{Uri.EscapeDataString(settings.ClientId.Trim())}/shahkar/verify"
            + $"?mobile={Uri.EscapeDataString(mobile)}"
            + $"&nationalCode={Uri.EscapeDataString(nationalCode)}"
            + $"&trackId={Uri.EscapeDataString(trackId)}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);

            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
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

            FinnotechEnvelope<FinnotechShahkarResult>? body =
                await response.Content.ReadFromJsonAsync<FinnotechEnvelope<FinnotechShahkarResult>>(cancellationToken);
            if (body is null)
            {
                return Result.Failure<bool>(ShahkarErrors.InvalidResponse);
            }

            if (!FinnotechResponse.IsSuccess(body.ResponseCode, body.Status) || body.Result?.IsValid is null)
            {
                return Result.Failure<bool>(ShahkarErrors.VerificationFailed);
            }

            return Result.Success(body.Result.IsValid.Value);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<bool>(ShahkarErrors.Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<bool>(ShahkarErrors.Timeout);
        }
    }
}
