namespace OrderPro.Modules.MarketingIntel.Application.HostReads;

public sealed record HostCustomerResponse(
    Guid Id,
    string Code,
    string Name,
    string Phone,
    bool IsActive,
    DateTime CreatedAt);

public sealed record HostStoreResponse(
    Guid Id,
    Guid CustomerId,
    string Name,
    string Code,
    string Phone,
    bool IsActive);

public sealed record HostOrderResponse(
    Guid Id,
    string OrderNumber,
    Guid CustomerId,
    Guid? StoreId,
    string Status,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc);

public sealed record HostOrderEconomicsResponse(
    Guid OrderId,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    long NetRevenueMinorUnits,
    string Currency,
    bool MarginAvailable,
    string Note);

public sealed record HostProductResponse(
    Guid Id,
    string Name,
    string Slug,
    string Sku,
    decimal BasePrice,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record HostStockResponse(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    DateTime? UpdatedAtUtc);

public sealed record HostCartResponse(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid? StoreId,
    int ItemCount,
    DateTime UpdatedAtUtc);

public sealed record HostIdentityResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Mobile,
    string Username,
    string Email,
    string Status);
