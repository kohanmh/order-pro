using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

internal sealed class FinnotechPostalCodeInquiryClient(
    HttpClient client,
    IFinnotechTokenService tokens,
    IOptions<FinnotechOptions> options) : IPostalCodeInquiry
{
    public async Task<Result<PostalCodeInquiryResult>> InquireAsync(
        string postalCode,
        CancellationToken cancellationToken)
    {
        FinnotechOptions settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ClientId))
        {
            return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.Misconfigured);
        }

        Result<string> token = await tokens.GetAccessTokenAsync(cancellationToken);
        if (token.IsFailure)
        {
            return Result.Failure<PostalCodeInquiryResult>(MapAuth(token.Error));
        }

        string trackId = Guid.NewGuid().ToString("N");
        string path =
            $"ecity/v2/clients/{Uri.EscapeDataString(settings.ClientId.Trim())}/postalCodeInquiryCoordinates"
            + $"?postalCode={Uri.EscapeDataString(postalCode)}"
            + $"&trackId={Uri.EscapeDataString(trackId)}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);

            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.ProviderError);
            }

            if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
            {
                return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.Timeout);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.NotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.ProviderError);
            }

            FinnotechEnvelope<FinnotechPostalResult>? body =
                await response.Content.ReadFromJsonAsync<FinnotechEnvelope<FinnotechPostalResult>>(cancellationToken);
            if (body is null || body.Result is null)
            {
                return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.InvalidResponse);
            }

            if (!FinnotechResponse.IsSuccess(body.ResponseCode, body.Status))
            {
                return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.NotFound);
            }

            FinnotechPostalResult row = body.Result;
            string code = NullIfWhiteSpace(row.PostalCode) ?? postalCode.Trim();
            return new PostalCodeInquiryResult(
                code,
                NullIfWhiteSpace(row.Province),
                NullIfWhiteSpace(row.TownShip),
                NullIfWhiteSpace(row.LocalityName),
                NullIfWhiteSpace(row.LocalityType),
                NullIfWhiteSpace(row.SubLocality),
                NullIfWhiteSpace(row.Street),
                NullIfWhiteSpace(row.Street2),
                NullIfWhiteSpace(row.HouseNumber),
                NullIfWhiteSpace(row.Address),
                NullIfWhiteSpace(row.Latitude),
                NullIfWhiteSpace(row.Longitude),
                NullIfWhiteSpace(body.TrackId));
        }
        catch (HttpRequestException)
        {
            return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.Timeout);
        }
    }

    private static Error MapAuth(Error error) =>
        error.Code switch
        {
            "Shahkar.Misconfigured" => PostalCodeInquiryErrors.Misconfigured,
            "Shahkar.Timeout" => PostalCodeInquiryErrors.Timeout,
            "Shahkar.Unavailable" => PostalCodeInquiryErrors.Unavailable,
            _ => PostalCodeInquiryErrors.ProviderError
        };

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
