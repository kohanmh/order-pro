namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranchIds;

public sealed record SearchVendorBranchIdsQuery(string SearchTerm) : IQuery<IReadOnlyList<Guid>>;
