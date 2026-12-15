namespace OrderPro.Modules.Identity.PublicApi;

public sealed record IdentityPostalCodeInquiryResult(
    string PostalCode,
    string? Province,
    string? TownShip,
    string? LocalityName,
    string? LocalityType,
    string? SubLocality,
    string? Street,
    string? Street2,
    string? HouseNumber,
    string? Address,
    string? Latitude,
    string? Longitude,
    string? TrackId);