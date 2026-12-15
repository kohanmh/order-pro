namespace OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;

public sealed record InquireMyStorePostalCodeResponse(
    Guid VerificationId,
    string PostalCode,
    string Address,
    decimal Latitude,
    decimal Longitude,
    int? CityId,
    string? ProvinceName,
    string? CityName);