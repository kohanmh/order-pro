using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;

namespace OrderPro.Modules.Customers.Infrastructure.Geography;

internal sealed class NeshanStoreAddressLookup(HttpClient client, IConfiguration configuration) : IStoreAddressLookup
{
    private static readonly Error Unavailable = Error.Problem(
        "Stores.AddressLookupUnavailable", "دریافت نشانی پیشنهادی در دسترس نیست. نشانی را دستی وارد کنید.");

    public async Task<Result<string>> FindAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        string? key = ReadSetting(configuration["NESHAN_REVERSE_API_KEY"], configuration["Neshan:ReverseApiKey"]);
        if (string.IsNullOrEmpty(key) || key.Any(char.IsWhiteSpace) ||
            !Uri.TryCreate(ReadSetting(configuration["NESHAN_REVERSE_URL"], configuration["Neshan:ReverseUrl"]), UriKind.Absolute, out Uri? endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo))
        {
            return Result.Failure<string>(Unavailable);
        }

        var addressUri = new UriBuilder(endpoint)
        {
            Query = string.Create(CultureInfo.InvariantCulture, $"lat={latitude}&lng={longitude}")
        };
        using var request = new HttpRequestMessage(HttpMethod.Get, addressUri.Uri);
        request.Headers.Add("Api-Key", key);

        try
        {
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<string>(Unavailable);
            }

            NeshanAddress? address = await response.Content.ReadFromJsonAsync<NeshanAddress>(cancellationToken);
            return string.IsNullOrWhiteSpace(address?.FormattedAddress)
                ? Result.Failure<string>(Unavailable)
                : Result.Success(address.FormattedAddress.Trim());
        }
        catch (HttpRequestException)
        {
            return Result.Failure<string>(Unavailable);
        }
        catch (JsonException)
        {
            return Result.Failure<string>(Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<string>(Unavailable);
        }
    }

    private static string? ReadSetting(string? environmentValue, string? sectionValue) =>
        string.IsNullOrWhiteSpace(environmentValue) ? sectionValue?.Trim() : environmentValue.Trim();

    private sealed record NeshanAddress([property: JsonPropertyName("formatted_address")] string? FormattedAddress);
}
