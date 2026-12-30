using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetActiveVendorOwners;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts;
using ProductSearchRow = OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts.SearchAdminVendorProductsQueryHandler.VendorProductRow;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries;

internal interface IVendorProductQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ActiveVendorOwnerResponse>> GetActiveVendorOwnersAsync(Guid[] productIds, CancellationToken cancellationToken);
    Task<VendorProductRow?> GetAdminVendorProductAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, List<VendorProductListRow> Rows)> GetAdminVendorProductsAsync(string term, Guid[] matchedProductIds, Guid? vendorId, Guid? branchId, bool? isActive, int page, int pageSize, CancellationToken cancellationToken);
    Task<List<ProductSearchRow>> SearchAdminVendorProductsAsync(string? search, Guid[] matchedProductIds, Guid? branchId, DateTime? createdAt, Guid? id, int take, CancellationToken cancellationToken);
}