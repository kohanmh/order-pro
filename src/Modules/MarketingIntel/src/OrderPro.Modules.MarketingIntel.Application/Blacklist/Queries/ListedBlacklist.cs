namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

public sealed record ListedBlacklist(
    Guid Id,
    BlacklistNamedRef? User,
    string Destination,
    string Reason,
    bool IsActive);
