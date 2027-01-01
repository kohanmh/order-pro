using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.ReadModels;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.KillSwitches.Queries;

internal sealed class KillSwitchesQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IKillSwitchesQueryRepository
{
    public Task<IReadOnlyList<KillSwitchState>> GetKillSwitchesAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Scope, IsBlocked, UpdatedAtUtc FROM [marketingintel].[KillSwitches];
            """;
        return executor.QueryAsync<KillSwitchState>(
            QueryConsistency.Strong, "MarketingIntel.GetKillSwitches", sql, null, cancellationToken);
    }
}
