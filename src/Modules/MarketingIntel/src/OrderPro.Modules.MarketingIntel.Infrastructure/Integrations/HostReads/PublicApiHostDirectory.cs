using OrderPro.Modules.Ordering.PublicApi.Intelligence;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.BuildingBlocks.Domain;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class PublicApiHostDirectory(ICustomerDirectoryApi directory, ICatalogIntelligenceApi catalog, IInventoryIntelligenceApi inventory, IIdentityUserDirectoryApi identity, IOrderingIntelligenceApi ordering, IHttpContextAccessor httpContextAccessor) : IHostDirectory
{
    public async Task<PaginatedResult<HostCustomerResponse>> ListCustomersAsync(
        int page,
        int pageSize,
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        DirectoryPage<DirectoryCustomer> result = await directory.ListDirectoryCustomersAsync(safePage, safeSize, searchTerm, cancellationToken);
        return new([.. result.Items.Select(Map)], result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<HostCustomerResponse?> GetCustomerAsync(Guid id, CancellationToken cancellationToken = default)
    {
        DirectoryCustomer? item = await directory.GetDirectoryCustomerAsync(id, cancellationToken);
        return item is null ? null : Map(item);
    }

    public async Task<PaginatedResult<HostStoreResponse>> ListStoresAsync(
        int page,
        int pageSize,
        Guid? customerId,
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        DirectoryPage<DirectoryStore> result = await directory.ListDirectoryStoresAsync(safePage, safeSize, customerId, searchTerm, cancellationToken);
        return new([.. result.Items.Select(Map)], result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<HostStoreResponse?> GetStoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        DirectoryStore? item = await directory.GetDirectoryStoreAsync(id, cancellationToken);
        return item is null ? null : Map(item);
    }

    public async Task<IReadOnlyList<HostOrderResponse>> ListOrdersAsync(
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default)
    {
        if (!OrderingRequest.HasBearerCaller(httpContextAccessor))
        {
            return [];
        }

        Result<IReadOnlyList<OrderingIntelligenceOrder>> result = await ordering.ListOrdersAsync(customerId, cancellationToken);
        return result.IsFailure || storeId is not null ? [] : [.. result.Value.Select(Map)];
    }

    public async Task<HostOrderResponse?> GetOrderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!OrderingRequest.HasBearerCaller(httpContextAccessor))
        {
            return null;
        }

        Result<OrderingIntelligenceOrder> result = await ordering.GetOrderAsync(id, cancellationToken);
        return result.IsFailure ? null : Map(result.Value);
    }

    public async Task<HostOrderEconomicsResponse?> GetOrderEconomicsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (!OrderingRequest.HasBearerCaller(httpContextAccessor))
        {
            return null;
        }

        Result<OrderingIntelligenceEconomics> result = await ordering.GetOrderEconomicsAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return null;
        }

        OrderingIntelligenceEconomics item = result.Value;
        return new HostOrderEconomicsResponse(
                item.OrderId,
                item.GrossMinorUnits,
                item.DiscountMinorUnits,
                item.TaxMinorUnits,
                item.NetMinorUnits,
                item.NetMinorUnits,
                item.Currency ?? "IRR",
                false,
                "Order cost and margin are not modeled.");
    }

    public async Task<PaginatedResult<HostProductResponse>> ListProductsAsync(
        int page,
        int pageSize,
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        if (!AuthorizedCatalog)
        {
            return new PaginatedResult<HostProductResponse>([], safePage, safeSize, 0);
        }

        Result<CatalogIntelligencePage> result = await catalog.ListProductsAsync(safePage, safeSize, searchTerm ?? string.Empty, cancellationToken);
        return result.IsFailure
            ? new PaginatedResult<HostProductResponse>([], safePage, safeSize, 0)
            : new PaginatedResult<HostProductResponse>([.. result.Value.Items.Select(Map)], result.Value.Page, result.Value.PageSize, result.Value.TotalCount);
    }

    public async Task<HostProductResponse?> GetProductAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!AuthorizedCatalog)
        {
            return null;
        }

        Result<CatalogIntelligenceProduct> result = await catalog.GetProductAsync(id, cancellationToken);
        return result.IsFailure ? null : Map(result.Value);
    }

    public async Task<IReadOnlyList<HostStockResponse>> ListStockAsync(
        Guid? productId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            Result<IReadOnlyList<InventoryIntelligenceStock>> result = await inventory.ListStocksAsync(productId, cancellationToken);
            return result.IsFailure ? [] : [.. result.Value.Select(item => new HostStockResponse(
                item.Id, item.ProductId, item.WarehouseId, item.Available, null))];
        }
        catch (Exception exception) when (exception is HttpRequestException or System.Data.Common.DbException or TimeoutException)
        {
            return [];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }
    public async Task<IReadOnlyList<HostCartResponse>> ListCartsAsync(
        Guid? customerId,
        CancellationToken cancellationToken = default)
    {
        if (!OrderingRequest.HasBearerCaller(httpContextAccessor))
        {
            return [];
        }

        Result<IReadOnlyList<OrderingIntelligenceCart>> result = await ordering.ListCartsAsync(customerId, cancellationToken);
        return result.IsFailure ? [] : [.. result.Value.Select(item => new HostCartResponse(
            item.Id,
            item.UserId,
            item.CustomerId,
            item.StoreId,
            item.ItemCount,
            item.UpdatedAtUtc))];
    }

    public async Task<HostIdentityResponse?> GetIdentityAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!AuthorizedCatalog)
        {
            return null;
        }
        IdentityUserDetails? item = await identity.GetUserDetailsAsync(userId, cancellationToken);
        return item is null
            ? null
            : new HostIdentityResponse(
                item.Id,
                item.FirstName ?? string.Empty,
                item.LastName ?? string.Empty,
                item.Mobile ?? string.Empty,
                item.Username ?? string.Empty,
                item.Email ?? string.Empty,
                item.Status ?? string.Empty);
    }

    private static (int Page, int PageSize) Clamp(int page, int pageSize)
    {
        (int normalizedPage, int normalizedSize, _) = PagingNormalizer.Normalize(page, pageSize, string.Empty);
        return (normalizedPage, normalizedSize);
    }

    private static HostCustomerResponse Map(DirectoryCustomer item) =>
        new(item.Id, item.Code ?? string.Empty, item.Name ?? string.Empty, item.Phone ?? string.Empty, item.IsActive, item.CreatedAt);

    private static HostStoreResponse Map(DirectoryStore item) =>
        new(item.Id, item.CustomerId, item.Name ?? string.Empty, item.Code ?? string.Empty, item.Phone ?? string.Empty, item.IsActive);

    private static HostOrderResponse Map(OrderingIntelligenceOrder item) =>
        new(
            item.Id,
            item.Id.ToString("D"),
            item.CustomerId,
            null,
            item.Status ?? string.Empty,
            item.SubtotalMinorUnits,
            item.DiscountMinorUnits,
            item.TaxMinorUnits,
            item.TotalMinorUnits,
            item.Currency ?? "IRR",
            item.CreatedAtUtc);

    private bool AuthorizedCatalog => httpContextAccessor.HttpContext is { User.Identity.IsAuthenticated: true } request
        && !string.IsNullOrWhiteSpace(request.Request.Headers.Authorization.ToString());

    private static HostProductResponse Map(CatalogIntelligenceProduct item) =>
        new(item.Id, item.Name ?? string.Empty, item.Slug ?? string.Empty, item.Sku ?? string.Empty, item.BasePrice, item.IsActive, item.CreatedAtUtc);
}
