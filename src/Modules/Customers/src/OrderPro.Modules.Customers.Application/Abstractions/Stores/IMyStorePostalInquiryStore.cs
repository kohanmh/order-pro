namespace OrderPro.Modules.Customers.Application.Abstractions.Stores;

public interface IMyStorePostalInquiryStore
{
    Task SaveAsync(MyStorePostalInquiryRecord record, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task<MyStorePostalInquiryRecord?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default);
}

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