using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.GetConsent;

public sealed record ConsentResponse(
    Guid Id,
    ConsentNamedRef? User,
    ConsentNamedRef? Customer,
    string Destination,
    string Purpose,
    string Channel,
    string Decision,
    string Source,
    string Notes,
    DateTime RecordedAtUtc,
    DateTime? GrantedAtUtc,
    DateTime? RevokedAtUtc);
