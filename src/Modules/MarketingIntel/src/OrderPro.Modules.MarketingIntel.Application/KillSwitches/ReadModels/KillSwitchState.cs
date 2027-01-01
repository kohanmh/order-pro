using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.ReadModels;

public sealed record KillSwitchState(KillScope Scope, bool IsBlocked, DateTime UpdatedAtUtc);
