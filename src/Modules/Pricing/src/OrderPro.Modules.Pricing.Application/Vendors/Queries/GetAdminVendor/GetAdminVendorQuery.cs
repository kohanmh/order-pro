using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;

public sealed record GetAdminVendorQuery(Guid Id) : IQuery<VendorAdminDetailResponse>;
