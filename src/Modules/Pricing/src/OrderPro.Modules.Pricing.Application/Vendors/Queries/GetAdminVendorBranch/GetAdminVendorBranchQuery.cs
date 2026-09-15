using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranch;

public sealed record GetAdminVendorBranchQuery(Guid Id) : IQuery<VendorBranchAdminResponse>;
