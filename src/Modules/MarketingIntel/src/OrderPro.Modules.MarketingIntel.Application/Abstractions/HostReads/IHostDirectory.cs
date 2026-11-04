using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;

public interface IHostDirectory
{
    Task<PaginatedResult<HostCustomerResponse>> ListCustomersAsync(
        int page,
        int pageSize,
        string searchTerm,
        CancellationToken cancellationToken = default);

    Task<HostCustomerResponse?> GetCustomerAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PaginatedResult<HostStoreResponse>> ListStoresAsync(
        int page,
        int pageSize,
        Guid? customerId,
        string searchTerm,
        CancellationToken cancellationToken = default);

    Task<HostStoreResponse?> GetStoreAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HostOrderResponse>> ListOrdersAsync(
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default);

    Task<HostOrderResponse?> GetOrderAsync(Guid id, CancellationToken cancellationToken = default);

    Task<HostOrderEconomicsResponse?> GetOrderEconomicsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PaginatedResult<HostProductResponse>> ListProductsAsync(
        int page,
        int pageSize,
        string searchTerm,
        CancellationToken cancellationToken = default);

    Task<HostProductResponse?> GetProductAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HostStockResponse>> ListStockAsync(
        Guid? productId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HostCartResponse>> ListCartsAsync(
        Guid? customerId,
        CancellationToken cancellationToken = default);

    Task<HostIdentityResponse?> GetIdentityAsync(Guid userId, CancellationToken cancellationToken = default);
}
