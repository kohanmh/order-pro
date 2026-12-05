namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorIds;

public sealed record GetActiveVendorIdsQuery(
    IReadOnlyCollection<Guid> VendorIds) : IQuery<IReadOnlyList<Guid>>;