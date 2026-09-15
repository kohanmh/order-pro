using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Roles;

internal sealed class RoleRepository(IdentityDbContext context) : IRoleRepository
{
    public async Task<Role?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        return await context.Roles.FindAsync([id], cancellationToken);
    }

    public async Task<IReadOnlyList<Role>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken)
    {
        if (ids == null || !ids.Any())
        {
            return [];
        }
        return await context.Roles.Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken);
    }

    public void Insert(Role role)
    {
        context.Roles.Add(role);
    }

    public async Task<bool> IsNameUniqueAsync(int roleId, string name, CancellationToken cancellationToken)
    {
        return !await context.Roles.AnyAsync(r => (roleId == 0 || r.Id != roleId) && r.Name == name, cancellationToken);
    }
}