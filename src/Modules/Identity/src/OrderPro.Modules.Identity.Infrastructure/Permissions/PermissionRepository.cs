using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Permissions;

internal sealed class PermissionRepository(IdentityDbContext context) : IPermissionRepository
{
    public async Task<List<Permission>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken)
    {
        if (ids == null || !ids.Any())
        {
            return [];
        }
        return await context.Permissions.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);
    }

}