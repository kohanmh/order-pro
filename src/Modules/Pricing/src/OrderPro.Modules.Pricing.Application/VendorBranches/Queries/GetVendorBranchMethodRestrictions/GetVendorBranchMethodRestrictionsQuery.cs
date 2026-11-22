namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions;

public sealed record GetVendorBranchMethodRestrictionsQuery(Guid VendorBranchId)
    : IQuery<VendorBranchMethodRestrictionsResponse>;
