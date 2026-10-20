namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

public sealed record ListedBlacklist(Guid Id, Guid? UserId, string Destination, string Reason, bool IsActive);
