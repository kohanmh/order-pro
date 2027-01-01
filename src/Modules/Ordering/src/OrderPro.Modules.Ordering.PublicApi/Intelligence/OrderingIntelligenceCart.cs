namespace OrderPro.Modules.Ordering.PublicApi.Intelligence;

public sealed record OrderingIntelligenceCart(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid? StoreId,
    int ItemCount,
    DateTime UpdatedAtUtc);
