using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.KillSwitches;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.KillSwitches.Commands;

internal sealed class KillSwitchCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<KillSwitch, Guid, MarketingIntelDbContext>(context), IKillSwitchCommandRepository
{
    public async Task<IReadOnlyList<KillSwitch>> GetKillSwitchesAsync(CancellationToken cancellationToken) =>
        await LoadAsync(_ => true, cancellationToken);

    public Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken) =>
        FirstRelatedAsync<KillSwitch>(item => item.Scope == scope, cancellationToken);
}
