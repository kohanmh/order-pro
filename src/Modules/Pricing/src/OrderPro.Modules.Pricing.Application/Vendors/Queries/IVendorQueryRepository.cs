using OrderPro.BuildingBlocks.Application.Data;
using ActiveVendorRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors.ListActiveVendorsQueryHandler.VendorRow;
using AdminVendorListRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors.GetAdminVendorsQueryHandler.VendorListRow;
using AdminVendorRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor.GetAdminVendorQueryHandler.VendorDetailRow;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorIds;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorOffers;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;
using VendorProfileRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles.LookupVendorProfilesQueryHandler.VendorRow;
using VendorSearchRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors.SearchVendorsQueryHandler.VendorRow;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries;

internal interface IVendorQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<Guid>> GetActiveVendorIdsAsync(Guid[] ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<ActiveBranchProductResponse>> GetActiveVendorOffersAsync(Guid vendorId, Guid[] productIds, CancellationToken cancellationToken);
    Task<AdminVendorRow?> GetAdminVendorAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<AdminVendorListRow> Rows)> GetAdminVendorsAsync(string term, bool? isActive, int page, int pageSize, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorDirectoryResponse>> GetVendorDirectoryAsync(CancellationToken cancellationToken);
    Task<bool> IsActiveVendorAsync(Guid vendorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetVendorProductIdsAsync(Guid vendorId, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<VendorSummaryResponse> Items)> GetVendorsAsync(string term, int page, int pageSize, CancellationToken cancellationToken);
    Task<IReadOnlyList<ActiveVendorRow>> ListActiveVendorsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorProfileRow>> LookupVendorProfilesAsync(Guid[] ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorLookupResponse>> LookupVendorsAsync(Guid[] ids, CancellationToken cancellationToken);
    Task<List<VendorSearchRow>> SearchVendorsAsync(string? search, DateTime? createdAt, Guid? id, int take, CancellationToken cancellationToken);
}