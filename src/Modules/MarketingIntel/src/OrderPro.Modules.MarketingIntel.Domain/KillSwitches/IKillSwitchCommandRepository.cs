using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.KillSwitches;

public interface IKillSwitchCommandRepository : IGenericCommandRepository<KillSwitch, Guid>
{
    Task<IReadOnlyList<KillSwitch>> GetKillSwitchesAsync(CancellationToken cancellationToken);

    Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken);
}
