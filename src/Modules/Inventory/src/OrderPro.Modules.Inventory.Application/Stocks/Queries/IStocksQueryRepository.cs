using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.SearchWarehouseProducts;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries;

internal interface IStocksQueryRepository : IQueryRepository
{
    Task<AvailableStockResponse?> GetAvailableStockAsync(Guid productId, Guid warehouseId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AvailableStockResponse>> GetBulkAvailableStockAsync(IReadOnlyList<BulkAvailableStockItem> items, CancellationToken cancellationToken);
    Task<AvailableStockResponse?> GetBulkAvailableStockAsync(Guid productId, Guid warehouseId, CancellationToken cancellationToken);
    Task<GetStocksQueryHandler.StockRow?> GetStockAsync(Guid stockId, CancellationToken cancellationToken);
    Task<int> GetStocksCountAsync(Guid? warehouseId, Guid? productId, int hasSearch, int hasProductMatch, int hasWarehouseMatch, IReadOnlyCollection<Guid> productIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken);
    Task<List<GetStocksQueryHandler.StockRow>> GetStocksRowsAsync(Guid? warehouseId, Guid? productId, int hasSearch, int hasProductMatch, int hasWarehouseMatch, IReadOnlyCollection<Guid> productIds, IReadOnlyCollection<Guid> warehouseIds, int offset, int pageSize, CancellationToken cancellationToken);
    Task<List<GetStocksQueryHandler.WarehouseMatchRow>> GetStocksWarehouseMatchesAsync(CancellationToken cancellationToken);
    Task<decimal?> GetStoreProductAvailabilityAsync(Guid productId, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken);
    Task<List<Guid>> LoadWarehouseIdsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken);
    Task<List<GetStoreProductsAvailabilityQueryHandler.StockRow>> GetStoreProductsAvailabilityAsync(IReadOnlyCollection<Guid> warehouseIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
    Task<bool> SearchWarehouseProductsWarehouseExistsAsync(Guid warehouseId, CancellationToken cancellationToken);
    Task<List<SearchWarehouseProductsQueryHandler.ProductRow>> SearchWarehouseProductsRowsAsync(Guid warehouseId, int hasProductFilter, IReadOnlyCollection<Guid> productIds, Guid? cursorId, int take, CancellationToken cancellationToken);
}
