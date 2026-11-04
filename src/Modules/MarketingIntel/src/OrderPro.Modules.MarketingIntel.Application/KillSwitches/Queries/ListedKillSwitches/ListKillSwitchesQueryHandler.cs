using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.ListedKillSwitches;

internal sealed class ListKillSwitchesQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListKillSwitchesQuery, IReadOnlyList<ListedKillSwitch>>
{
    public async Task<Result<IReadOnlyList<ListedKillSwitch>>> Handle(ListKillSwitchesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<KillSwitch> rows = await store.GetKillSwitchesAsync(cancellationToken);
        return rows.Select(item => new ListedKillSwitch(item.Scope.ToString(), item.IsBlocked, item.UpdatedAtUtc)).ToArray();
    }
}
