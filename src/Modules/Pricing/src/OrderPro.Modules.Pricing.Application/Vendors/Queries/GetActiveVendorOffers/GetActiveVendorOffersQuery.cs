using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorOffers;

public sealed record GetActiveVendorOffersQuery(Guid VendorId, IReadOnlyList<Guid> ProductIds)
    : IQuery<IReadOnlyList<ActiveBranchProductResponse>>;
