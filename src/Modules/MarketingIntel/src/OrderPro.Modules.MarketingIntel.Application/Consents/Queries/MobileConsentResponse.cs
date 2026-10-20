namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries;

public sealed record MobileConsentResponse(
    Guid Id,
    string Purpose,
    string Channel,
    string Status,
    Guid? CustomerId,
    DateTime UpdatedAtUtc,
    bool Locked);
