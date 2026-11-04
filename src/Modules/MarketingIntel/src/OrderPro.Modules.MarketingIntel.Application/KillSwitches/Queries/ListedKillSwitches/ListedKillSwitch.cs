namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.ListedKillSwitches;

public sealed record ListedKillSwitch(string Scope, bool IsBlocked, DateTime UpdatedAtUtc);
