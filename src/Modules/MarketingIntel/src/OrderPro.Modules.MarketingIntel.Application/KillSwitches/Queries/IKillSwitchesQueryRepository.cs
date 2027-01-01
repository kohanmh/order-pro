using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.ReadModels;
namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries;

public interface IKillSwitchesQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<KillSwitchState>> GetKillSwitchesAsync(CancellationToken cancellationToken);
}
