namespace OrderPro.Modules.Ordering.PublicApi.Intelligence;

public sealed record OrderingIntelligenceStat(
    Guid CustomerId,
    Guid? UserId,
    int Frequency,
    long MonetaryMinorUnits,
    DateTime LastOrderAtUtc);
