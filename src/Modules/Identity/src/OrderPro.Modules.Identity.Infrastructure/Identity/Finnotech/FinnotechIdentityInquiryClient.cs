using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

internal sealed class FinnotechIdentityInquiryClient(
    HttpClient client,
    IFinnotechTokenService tokens,
    IOptions<FinnotechOptions> options) : IIdentityInquiry
{
    public async Task<Result<IdentityInquiryResult>> InquireAsync(
        string nationalCode,
        string birthDate,
        CancellationToken cancellationToken)
    {
        FinnotechOptions settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ClientId))
        {
            return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.Misconfigured);
        }

        Result<string> token = await tokens.GetAccessTokenAsync(cancellationToken);
        if (token.IsFailure)
        {
            return Result.Failure<IdentityInquiryResult>(MapAuth(token.Error));
        }

        string trackId = Guid.NewGuid().ToString("N");
        string path =
            $"kyc/v2/clients/{Uri.EscapeDataString(settings.ClientId.Trim())}/identificationInquiry"
            + $"?nationalCode={Uri.EscapeDataString(nationalCode)}"
            + $"&birthDate={Uri.EscapeDataString(birthDate)}"
            + $"&trackId={Uri.EscapeDataString(trackId)}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);

            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.AuthenticationFailed);
            }

            if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
            {
                return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.Timeout);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.NotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.ProviderError);
            }

            FinnotechEnvelope<FinnotechIdentificationResult>? body =
                await response.Content.ReadFromJsonAsync<FinnotechEnvelope<FinnotechIdentificationResult>>(cancellationToken);
            if (body is null || body.Result is null)
            {
                return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.InvalidResponse);
            }

            if (!FinnotechResponse.IsSuccess(body.ResponseCode, body.Status))
            {
                return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.NotFound);
            }

            FinnotechIdentificationResult row = body.Result;
            if (string.IsNullOrWhiteSpace(row.FirstName) || string.IsNullOrWhiteSpace(row.LastName))
            {
                return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.InvalidResponse);
            }

            // Finnotech may omit identityNo; fall back to the inquired national code.
            string? identityNo = NullIfWhiteSpace(row.IdentityNo?.ToString()) ?? nationalCode;

            return new IdentityInquiryResult(
                row.FirstName.Trim(),
                row.LastName.Trim(),
                NullIfWhiteSpace(row.FatherName),
                NullIfWhiteSpace(row.BirthDate),
                NullIfWhiteSpace(row.NationalId),
                NullIfWhiteSpace(row.Gender),
                NullIfWhiteSpace(row.DeathStatus),
                identityNo,
                NullIfWhiteSpace(row.IdentitySeri),
                NullIfWhiteSpace(row.IdentitySerial),
                NullIfWhiteSpace(row.OfficeName),
                NullIfWhiteSpace(body.TrackId));
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.Timeout);
        }
    }

    private static Error MapAuth(Error error) =>
        error.Code switch
        {
            "Shahkar.Misconfigured" => IdentityInquiryErrors.Misconfigured,
            "Shahkar.Timeout" => IdentityInquiryErrors.Timeout,
            "Shahkar.Unavailable" => IdentityInquiryErrors.Unavailable,
            _ => IdentityInquiryErrors.AuthenticationFailed
        };

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
