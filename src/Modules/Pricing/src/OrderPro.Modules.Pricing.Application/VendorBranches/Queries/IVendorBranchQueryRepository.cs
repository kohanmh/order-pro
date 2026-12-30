using OrderPro.BuildingBlocks.Application.Data;
using MethodRestrictionRow = OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions.GetVendorBranchMethodRestrictionsQueryHandler.RestrictionRow;
using OfferProductRow = OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds.GetActiveBranchProductIdsQueryHandler.OfferProductRow;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranchIds;
using SearchBranchRow = OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches.SearchVendorBranchesQueryHandler.BranchRow;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries;

internal interface IVendorBranchQueryRepository : IQueryRepository
{
    Task<List<OfferProductRow>> GetActiveBranchProductIdsAsync(Guid[] branchIds, Guid? vendorId, Guid[]? productIds, CancellationToken cancellationToken);
    Task<List<ActiveBranchProductResponse>> GetActiveBranchProductsAsync(Guid[] branchIds, Guid? vendorProductId, Guid[]? productIds, CancellationToken cancellationToken);
    Task<(BranchRow? Header, IReadOnlyList<RestrictionRow> Rows)> GetAdminVendorBranchAsync(Guid id, CancellationToken cancellationToken);
    Task<(IReadOnlyList<VendorBranchListRow> Rows, int TotalCount)> GetAdminVendorBranchesAsync(GetAdminVendorBranchesQueryHandler.Parameters parameters, CancellationToken cancellationToken);
    Task<List<BranchCoverageResponse>> GetBranchCoverageAsync(Guid branchId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BranchCoverageMatchResponse>> MatchBranchCoverageAsync(decimal longitude, decimal latitude, CancellationToken cancellationToken);
    Task<(GetVendorBranchMethodRestrictionsQueryHandler.BranchRow? Header, IReadOnlyList<MethodRestrictionRow> Rows)> GetVendorBranchMethodRestrictionsAsync(Guid branchId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetVendorBranchProductIdsAsync(Guid branchId, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorBranchLookupResponse>> LookupVendorBranchesAsync(Guid[] ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> SearchVendorBranchIdsAsync(string term, CancellationToken cancellationToken);
    Task<List<SearchBranchRow>> SearchVendorBranchesAsync(Guid? vendorId, string? search, string? cursorName, Guid? cursorId, int take, CancellationToken cancellationToken);
}