using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;

public sealed record GetAdminVendorPriceQuery(Guid Id) : IQuery<VendorPriceAdminResponse>;
