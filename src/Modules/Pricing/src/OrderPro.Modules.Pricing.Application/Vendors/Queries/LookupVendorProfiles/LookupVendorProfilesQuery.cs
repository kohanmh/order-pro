namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles;

public sealed record LookupVendorProfilesQuery(IReadOnlyCollection<Guid> VendorIds)
    : IQuery<IReadOnlyList<VendorProfileResponse>>;

public sealed record VendorProfileResponse(
    Guid Id,
    string Name,
    string? ImagePath);
