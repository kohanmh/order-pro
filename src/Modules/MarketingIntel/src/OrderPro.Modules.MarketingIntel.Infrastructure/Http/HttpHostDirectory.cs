using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class HttpHostDirectory(HttpClient http, IHttpContextAccessor httpContextAccessor) : IHostDirectory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<PaginatedResult<HostCustomerResponse>> ListCustomersAsync(
        int page,
        int pageSize,
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        (int safePage, int safeSize) = Clamp(page, pageSize);
        string term = Uri.EscapeDataString(searchTerm ?? string.Empty);
        PageDto<CustomerWire>? pageDto = await GetAsync<PageDto<CustomerWire>>(
            $"v1/customers?page={safePage}&pageSize={safeSize}&searchTerm={term}",
            cancellationToken);
        List<HostCustomerResponse> items = [.. (pageDto?.Items ?? []).Select(Map)];
        return new PaginatedResult<HostCustomerResponse>(items, pageDto?.Page ?? safePage, pageDto?.PageSize ?? safeSize, pageDto?.TotalCount ?? 0);
    }

    public async Task<HostCustomerResponse?> GetCustomerAsync(Guid id, CancellationToken cancellationToken = default)
    {
        CustomerWire? item = await GetAsync<CustomerWire>($"v1/customers/{id:D}", cancellationToken);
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
        string term = Uri.EscapeDataString(searchTerm ?? string.Empty);
        string customer = customerId is Guid value ? value.ToString("D") : string.Empty;
        PageDto<StoreWire>? pageDto = await GetAsync<PageDto<StoreWire>>(
            $"v1/stores?page={safePage}&pageSize={safeSize}&customerId={customer}&searchTerm={term}",
            cancellationToken);
        List<HostStoreResponse> items = [.. (pageDto?.Items ?? []).Select(Map)];
        return new PaginatedResult<HostStoreResponse>(items, pageDto?.Page ?? safePage, pageDto?.PageSize ?? safeSize, pageDto?.TotalCount ?? 0);
    }

    public async Task<HostStoreResponse?> GetStoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        StoreDetailWire? item = await GetAsync<StoreDetailWire>($"v1/stores/{id:D}", cancellationToken);
        return item is null
            ? null
            : new HostStoreResponse(
                item.Id,
                item.Customer?.Id ?? Guid.Empty,
                item.Name ?? string.Empty,
                item.Code ?? string.Empty,
                item.Phone ?? string.Empty,
                item.IsActive);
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
        string term = Uri.EscapeDataString(searchTerm ?? string.Empty);
        PageDto<ProductWire>? pageDto = await GetAsync<PageDto<ProductWire>>(
            $"v1/catalog/intelligence/products?page={safePage}&pageSize={safeSize}&searchTerm={term}",
            cancellationToken);
        List<HostProductResponse> items = [.. (pageDto?.Items ?? []).Select(Map)];
        return new PaginatedResult<HostProductResponse>(items, pageDto?.Page ?? safePage, pageDto?.PageSize ?? safeSize, pageDto?.TotalCount ?? 0);
    }

    public async Task<HostProductResponse?> GetProductAsync(Guid id, CancellationToken cancellationToken = default)
    {
        ProductWire? item = await GetAsync<ProductWire>($"v1/catalog/intelligence/products/{id:D}", cancellationToken);
        return item is null ? null : Map(item);
    }

    public async Task<IReadOnlyList<HostStockResponse>> ListStockAsync(
        Guid? productId,
        CancellationToken cancellationToken = default)
    {
        string product = productId is Guid value ? $"?productId={value:D}" : string.Empty;
        StockWire[] items =
            await GetAsync<StockWire[]>($"v1/inventory/intelligence/stocks{product}", cancellationToken) ?? [];
        return [.. items.Select(item => new HostStockResponse(
            item.Id,
            item.Product?.Id ?? Guid.Empty,
            item.Warehouse?.Id ?? Guid.Empty,
            item.Available,
            null))];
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
        IdentityWire? item = await GetAsync<IdentityWire>($"v1/users/{userId:D}", cancellationToken);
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

    private static HostCustomerResponse Map(CustomerWire item) =>
        new(item.Id, item.Code ?? string.Empty, item.Name ?? string.Empty, item.Phone ?? string.Empty, item.IsActive, item.CreatedAt);

    private static HostStoreResponse Map(StoreWire item) =>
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

    private static HostProductResponse Map(ProductWire item) =>
        new(item.Id, item.Name ?? string.Empty, item.Slug ?? string.Empty, item.Sku ?? string.Empty, item.BasePrice, item.IsActive, item.CreatedAtUtc);

    private sealed record PageDto<T>(List<T>? Items, int Page, int PageSize, int TotalCount);

    private sealed record CustomerWire(Guid Id, string? Code, string? Name, string? Phone, bool IsActive, DateTime CreatedAt);

    private sealed record StoreWire(Guid Id, Guid CustomerId, string? Name, string? Code, string? Phone, bool IsActive);

    private sealed record StoreDetailWire(Guid Id, NamedWire? Customer, string? Name, string? Code, string? Phone, bool IsActive);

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

    private sealed record ProductWire(
        Guid Id,
        string? Name,
        string? Slug,
        string? Sku,
        decimal BasePrice,
        bool IsActive,
        DateTime CreatedAtUtc);

    private sealed record StockWire(Guid Id, decimal Available, NamedWire? Product, NamedWire? Warehouse);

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
