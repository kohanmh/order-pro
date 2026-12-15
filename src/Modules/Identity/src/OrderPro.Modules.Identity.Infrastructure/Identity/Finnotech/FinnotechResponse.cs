using System.Text.Json.Serialization;

namespace OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

internal static class FinnotechResponse
{
    public static bool IsSuccess(string? responseCode, string? status)
    {
        if (!string.Equals(status, "DONE", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(responseCode) || responseCode.Length < 5)
        {
            return true;
        }

        return responseCode.EndsWith("00000", StringComparison.Ordinal);
    }
}

internal sealed record FinnotechEnvelope<T>(
    [property: JsonPropertyName("responseCode")] string? ResponseCode,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("trackId")] string? TrackId,
    [property: JsonPropertyName("result")] T? Result,
    [property: JsonPropertyName("error")] FinnotechErrorDetail? Error);

internal sealed record FinnotechErrorDetail(
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("message")] string? Message);

internal sealed record FinnotechShahkarResult(
    [property: JsonPropertyName("isValid")] bool? IsValid);

internal sealed record FinnotechIdentificationResult(
    [property: JsonPropertyName("firstName")] string? FirstName,
    [property: JsonPropertyName("lastName")] string? LastName,
    [property: JsonPropertyName("birthDate")] string? BirthDate,
    [property: JsonPropertyName("fatherName")] string? FatherName,
    [property: JsonPropertyName("deathStatus")] string? DeathStatus,
    [property: JsonPropertyName("nationalId")] string? NationalId,
    [property: JsonPropertyName("gender")] string? Gender,
    [property: JsonPropertyName("identityNo")] object? IdentityNo,
    [property: JsonPropertyName("identitySeri")] string? IdentitySeri,
    [property: JsonPropertyName("identitySerial")] string? IdentitySerial,
    [property: JsonPropertyName("officeName")] string? OfficeName);

internal sealed record FinnotechPostalResult(
    [property: JsonPropertyName("postalCode")] string? PostalCode,
    [property: JsonPropertyName("province")] string? Province,
    [property: JsonPropertyName("townShip")] string? TownShip,
    [property: JsonPropertyName("localityName")] string? LocalityName,
    [property: JsonPropertyName("localityType")] string? LocalityType,
    [property: JsonPropertyName("subLocality")] string? SubLocality,
    [property: JsonPropertyName("street")] string? Street,
    [property: JsonPropertyName("street2")] string? Street2,
    [property: JsonPropertyName("houseNumber")] string? HouseNumber,
    [property: JsonPropertyName("address")] string? Address,
    [property: JsonPropertyName("latitude")] string? Latitude,
    [property: JsonPropertyName("longitude")] string? Longitude);
