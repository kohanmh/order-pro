namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.ReadModels;

public sealed record ListBlacklistRow(
    Guid Id,
    Guid? UserId,
    string Destination,
    string Reason,
    bool IsActive);
