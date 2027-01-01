using OrderPro.Modules.MarketingIntel.Application.KillSwitches.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.ListedKillSwitches;

internal sealed class ListKillSwitchesQueryHandler(IKillSwitchesQueryRepository queries) : IQueryHandler<ListKillSwitchesQuery, IReadOnlyList<ListedKillSwitch>>
{
    public async Task<Result<IReadOnlyList<ListedKillSwitch>>> Handle(ListKillSwitchesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<KillSwitchState> rows = await queries.GetKillSwitchesAsync(cancellationToken);
        return rows.Select(item => new ListedKillSwitch(item.Scope.ToString(), item.IsBlocked, item.UpdatedAtUtc)).ToArray();
    }
}
