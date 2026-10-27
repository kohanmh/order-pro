namespace OrderPro.Modules.Engagement.Application.Abstractions.Pricing;

public sealed record VendorLookupDto(Guid Id, string Name);

public interface IPricingClient
{
    Task<IReadOnlyList<VendorLookupDto>> GetVendorsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default);
}
