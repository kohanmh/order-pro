using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class CachedCustomerRegistrationInquiryStore(ICacheService cache) : ICustomerRegistrationInquiryStore
{
    private static string Key(Guid verificationId) =>
        $"identity:customer-registration-inquiry:{verificationId:N}";

    public Task SaveAsync(
        CustomerRegistrationInquiryRecord record,
        TimeSpan ttl,
        CancellationToken cancellationToken = default) =>
        cache.SetAsync(Key(record.VerificationId), record, ttl, cancellationToken);

    public Task<CustomerRegistrationInquiryRecord?> GetAsync(
        Guid verificationId,
        CancellationToken cancellationToken = default) =>
        cache.GetAsync<CustomerRegistrationInquiryRecord>(Key(verificationId), cancellationToken);

    public Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(Key(verificationId), cancellationToken);
}
