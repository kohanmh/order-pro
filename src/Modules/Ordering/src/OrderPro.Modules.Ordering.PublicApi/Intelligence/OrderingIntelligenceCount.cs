namespace OrderPro.Modules.Ordering.PublicApi.Intelligence;

public sealed record OrderingIntelligenceCount(
    Guid CustomerId,
    int Count);
