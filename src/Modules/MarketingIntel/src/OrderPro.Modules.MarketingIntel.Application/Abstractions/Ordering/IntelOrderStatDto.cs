namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

public sealed record IntelOrderStatDto(
    Guid CustomerId,
    Guid? UserId,
    int Frequency,
    long MonetaryMinorUnits,
    DateTime LastOrderAtUtc);
