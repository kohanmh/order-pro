using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.ListedKillSwitches;

public sealed record ListKillSwitchesQuery : IQuery<IReadOnlyList<ListedKillSwitch>>;
