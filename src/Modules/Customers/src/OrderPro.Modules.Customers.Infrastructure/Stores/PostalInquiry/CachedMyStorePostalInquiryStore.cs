using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class CachedMyStorePostalInquiryStore(ICacheService cache) : IMyStorePostalInquiryStore
{
    private static string Key(Guid verificationId) =>
        $"customers:my-store-postal-inquiry:v2:{verificationId:N}";

    public Task SaveAsync(MyStorePostalInquiryRecord record, TimeSpan ttl, CancellationToken cancellationToken = default) =>
        cache.SetAsync(Key(record.VerificationId), record, ttl, cancellationToken);

    public Task<MyStorePostalInquiryRecord?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default) =>
        cache.GetAsync<MyStorePostalInquiryRecord>(Key(verificationId), cancellationToken);

    public Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(Key(verificationId), cancellationToken);
}
