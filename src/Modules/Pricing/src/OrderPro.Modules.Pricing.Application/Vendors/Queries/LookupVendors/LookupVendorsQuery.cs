namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;

public sealed record LookupVendorsQuery(IReadOnlyCollection<Guid> VendorIds)
    : IQuery<IReadOnlyList<VendorLookupResponse>>;