namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;

public sealed record ListActiveVendorsQuery : IQuery<IReadOnlyList<ActiveVendorResponse>>;
