namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetActiveVendorOwners;

public sealed record GetActiveVendorOwnersQuery(IReadOnlyCollection<Guid> ProductIds)
    : IQuery<IReadOnlyList<ActiveVendorOwnerResponse>>;
