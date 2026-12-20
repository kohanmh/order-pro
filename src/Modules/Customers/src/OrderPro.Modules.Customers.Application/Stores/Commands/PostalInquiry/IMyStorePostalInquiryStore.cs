namespace OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;

public interface IMyStorePostalInquiryStore
{
    Task SaveAsync(MyStorePostalInquiryRecord record, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task<MyStorePostalInquiryRecord?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default);
}
