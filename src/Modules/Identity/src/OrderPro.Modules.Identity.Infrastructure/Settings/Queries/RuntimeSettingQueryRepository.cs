using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Settings.Queries;

namespace OrderPro.Modules.Identity.Infrastructure.Settings.Queries;

internal sealed class RuntimeSettingQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : IRuntimeSettingQueryRepository
{
    public Task<IReadOnlyList<RuntimeSettingReadRow>> ListAsync(CancellationToken cancellationToken) =>
        executor.QueryAsync<RuntimeSettingReadRow>(QueryConsistency.Strong, "identity.RuntimeSettings.ListAsync",
            "SELECT [Key], [Value], UpdatedBy, UpdatedAtUtc FROM [identity].RuntimeSettings ORDER BY [Key];", null, cancellationToken);
}
