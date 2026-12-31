using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Permissions.Queries;
using OrderPro.Modules.Identity.Application.Permissions.Queries.All;

namespace OrderPro.Modules.Identity.Infrastructure.Permissions.Queries;

internal sealed class PermissionQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : IPermissionQueryRepository
{
    public Task<IReadOnlyList<PermissionQueryItem>> GetAllAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.Id,
                p.Name,
                p.DisplayNameFa,
                p.Resource,
                p.ResourceFa,
                p.Application
            FROM [identity].Permissions AS p
            ORDER BY p.Application, p.Resource, p.DisplayNameFa, p.Id
            """;
        return executor.QueryAsync<PermissionQueryItem>(QueryConsistency.Strong, "identity.Permission.GetAllAsync", sql, null, cancellationToken);
    }
}
