namespace OrderPro.Modules.MarketingIntel.Domain.Rfm;

public sealed record RfmOrderStat(
    Guid CustomerId,
    Guid? UserId,
    int Frequency,
    long MonetaryMinorUnits,
    DateTime LastOrderAtUtc);
