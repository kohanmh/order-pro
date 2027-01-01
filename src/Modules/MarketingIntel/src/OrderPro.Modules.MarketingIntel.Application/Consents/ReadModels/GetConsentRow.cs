namespace OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;

public sealed record GetConsentRow(
    Guid Id,
    Guid? UserId,
    Guid? CustomerId,
    string Destination,
    string Purpose,
    string Channel,
    string Decision,
    string Source,
    string Notes,
    DateTime RecordedAtUtc,
    DateTime? GrantedAtUtc,
    DateTime? RevokedAtUtc);
