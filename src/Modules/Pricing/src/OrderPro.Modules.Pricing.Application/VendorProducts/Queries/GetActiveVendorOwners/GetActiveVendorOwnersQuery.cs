namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetActiveVendorOwners;

public sealed record GetActiveVendorOwnersQuery(IReadOnlyCollection<Guid> ProductIds)
    : IQuery<IReadOnlyList<ActiveVendorOwnerResponse>>;

public sealed record ActiveVendorOwnerResponse(Guid ProductId, Guid VendorId);
