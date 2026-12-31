using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.Permissions.Queries.All;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries;

internal interface IPermissionQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<PermissionQueryItem>> GetAllAsync(CancellationToken cancellationToken);
}
