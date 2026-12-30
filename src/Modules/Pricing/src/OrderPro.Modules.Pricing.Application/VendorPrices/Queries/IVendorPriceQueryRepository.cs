using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPriceHistory;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;
namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries;

internal interface IVendorPriceQueryRepository : IQueryRepository
{
    Task<VendorPriceDetailRow?> GetAdminVendorPriceAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> VendorPriceExistsAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorPriceHistoryResponse>> GetAdminVendorPriceHistoryAsync(Guid vendorPriceId, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<PriceRow> Rows)> GetAdminVendorPricesAsync(GetAdminVendorPricesQuery request, string? search, Guid[] matchedProductIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, int page, int pageSize, CancellationToken cancellationToken);
}