namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranch;

public sealed record GetAdminVendorBranchQuery(Guid Id) : IQuery<VendorBranchAdminResponse>;
