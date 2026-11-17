using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;

public sealed record GetAdminVendorProductQuery(Guid Id) : IQuery<VendorProductAdminResponse>;
