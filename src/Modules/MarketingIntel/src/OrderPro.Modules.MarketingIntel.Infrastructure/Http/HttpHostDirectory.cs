using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.BuildingBlocks.Domain;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class HttpHostDirectory(ICustomerDirectoryApi directory, ICatalogIntelligenceApi catalog, IInventoryIntelligenceApi inventory, IIdentityUserDirectoryApi identity, HttpClient http, IHttpContextAccessor httpContextAccessor) : IHostDirectory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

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
        string customer = customerId is Guid value ? $"?customerId={value:D}" : string.Empty;
        OrderWire[] items =
            await GetAsync<OrderWire[]>($"v1/ordering/intelligence/orders{customer}", cancellationToken) ?? [];
        IEnumerable<OrderWire> filtered = storeId is Guid store
            ? items.Where(item => item.StoreId == store)
            : items;
        return [.. filtered.Select(Map)];
    }

    public async Task<HostOrderResponse?> GetOrderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        OrderWire? item = await GetAsync<OrderWire>($"v1/ordering/intelligence/orders/{id:D}", cancellationToken);
        return item is null ? null : Map(item);
    }

    public async Task<HostOrderEconomicsResponse?> GetOrderEconomicsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EconomicsWire? item =
            await GetAsync<EconomicsWire>($"v1/ordering/intelligence/orders/{id:D}/economics", cancellationToken);
        return item is null
            ? null
            : new HostOrderEconomicsResponse(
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
        string customer = customerId is Guid value ? $"?customerId={value:D}" : string.Empty;
        CartWire[] items =
            await GetAsync<CartWire[]>($"v1/ordering/intelligence/carts{customer}", cancellationToken) ?? [];
        return [.. items.Select(item => new HostCartResponse(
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

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        if (http.BaseAddress is null)
        {
            return default;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            BearerForwarder.Apply(request, httpContextAccessor);
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return default;
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return default;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return default;
        }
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

    private static HostOrderResponse Map(OrderWire item) =>
        new(
            item.Id,
            item.Id.ToString("D"),
            item.CustomerId,
            item.StoreId,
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


    private sealed record NamedWire(Guid Id, string? Name);

    private sealed record OrderWire(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        string? Status,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long TotalMinorUnits,
        string? Currency,
        DateTime CreatedAtUtc);

    private sealed record EconomicsWire(
        Guid OrderId,
        long GrossMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long NetMinorUnits,
        string? Currency);



    private sealed record CartWire(Guid Id, Guid UserId, Guid CustomerId, Guid? StoreId, int ItemCount, DateTime UpdatedAtUtc);

    private sealed record IdentityWire(
        Guid Id,
        string? FirstName,
        string? LastName,
        string? Mobile,
        string? Username,
        string? Email,
        string? Status);
}
