using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPriceHistory;

public sealed record VendorPriceHistoryResponse(
    Guid Id,
    Guid VendorPriceId,
    Guid VendorProductId,
    Guid? CustomerId,
    Guid? StoreId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    bool IsActive,
    string ChangeKind,
    Guid? ChangedByUserId,
    DateTime ChangedAtUtc,
    string ScopeKind);

public sealed record GetAdminVendorPriceHistoryQuery(Guid VendorPriceId)
    : IQuery<IReadOnlyList<VendorPriceHistoryResponse>>;
