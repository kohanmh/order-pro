namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

public sealed record ListedConsent(
    Guid Id,
    ConsentNamedRef? User,
    string Destination,
    string Purpose,
    string Channel,
    string Decision,
    DateTime RecordedAtUtc,
    DateTime? GrantedAtUtc,
    DateTime? RevokedAtUtc);
