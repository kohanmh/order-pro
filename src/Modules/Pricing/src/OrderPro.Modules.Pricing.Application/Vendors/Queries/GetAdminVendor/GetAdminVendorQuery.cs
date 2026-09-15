using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;

public sealed record GetAdminVendorQuery(Guid Id) : IQuery<VendorAdminResponse>;
