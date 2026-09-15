using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorProductIds;

public sealed record GetVendorProductIdsQuery(Guid VendorId) : IQuery<IReadOnlyList<Guid>>;
