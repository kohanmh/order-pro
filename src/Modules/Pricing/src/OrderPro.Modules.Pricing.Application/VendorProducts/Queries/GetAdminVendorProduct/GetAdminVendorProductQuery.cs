using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;

public sealed record GetAdminVendorProductQuery(Guid Id) : IQuery<VendorProductAdminResponse>;
