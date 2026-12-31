using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Permissions;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Permissions;

internal sealed class PermissionCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<Permission, int, IdentityDbContext>(session), IPermissionCommandRepository
{
    public async Task<List<Permission>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken)
    {
        if (ids == null || !ids.Any())
        {
            return [];
        }
        return await LoadAsync(p => ids.Contains(p.Id), cancellationToken);
    }

}