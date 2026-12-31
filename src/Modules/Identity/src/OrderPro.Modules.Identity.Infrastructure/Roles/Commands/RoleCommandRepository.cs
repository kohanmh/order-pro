using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Roles;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Roles;

internal sealed class RoleCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<Role, int, IdentityDbContext>(session), IRoleCommandRepository
{

    public Task<Role?> GetWithPermissionsAsync(int id, CancellationToken cancellationToken = default)
    {
        return LoadWithAsync(role => role.Id == id, role => role.Permissions, cancellationToken);
    }

    public Task<bool> HasAssignedUsersAsync(int roleId, CancellationToken cancellationToken = default)
    {
        return ExistsAsync(
            role => role.Id == roleId && role.Users.Any(),
            cancellationToken);
    }

    public async Task<IReadOnlyList<Role>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken)
    {
        if (ids == null || !ids.Any())
        {
            return [];
        }
        return await LoadAsync(r => ids.Contains(r.Id), cancellationToken);
    }



    public async Task<bool> IsNameUniqueAsync(int roleId, string name, CancellationToken cancellationToken)
    {
        return !await ExistsAsync(r => (roleId == 0 || r.Id != roleId) && r.Name == name, cancellationToken);
    }
}
