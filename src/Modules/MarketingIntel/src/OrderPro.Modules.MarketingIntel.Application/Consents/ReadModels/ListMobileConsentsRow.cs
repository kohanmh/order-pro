namespace OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;

public sealed record ListMobileConsentsRow(
    Guid Id,
    string Purpose,
    string Channel,
    string Decision,
    DateTime RecordedAtUtc);
