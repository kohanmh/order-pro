namespace OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;

public sealed record MyStorePostalInquiryRecord(
    Guid VerificationId,
    Guid CustomerId,
    Guid UserId,
    string PostalCode,
    string Address,
    decimal Latitude,
    decimal Longitude,
    int? CityId,
    string? ProvinceName,
    string? CityName,
    DateTime ExpiresAtUtc);
