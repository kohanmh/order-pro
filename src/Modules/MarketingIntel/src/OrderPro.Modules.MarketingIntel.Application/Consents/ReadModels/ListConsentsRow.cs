namespace OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;

public sealed record ListConsentsRow(
    Guid Id,
    Guid? UserId,
    string Destination,
    string Purpose,
    string Channel,
    string Decision,
    DateTime RecordedAtUtc,
    DateTime? GrantedAtUtc,
    DateTime? RevokedAtUtc);
