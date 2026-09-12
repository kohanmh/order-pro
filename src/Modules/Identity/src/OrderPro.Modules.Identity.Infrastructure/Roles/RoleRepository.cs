using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Roles;

internal sealed class RoleRepository(IdentityDbContext context) : IRoleRepository
{
    public async Task<Role?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        return await context.Roles.FindAsync([id], cancellationToken);
    }

    public void Insert(Role role)
    {
        context.Roles.Add(role);
    }
}