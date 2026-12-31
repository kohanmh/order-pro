using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.Roles;

public interface IRoleCommandRepository : IGenericCommandRepository<Role, int>
{
    Task<IReadOnlyList<Role>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken);
    Task<Role?> GetWithPermissionsAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> HasAssignedUsersAsync(int roleId, CancellationToken cancellationToken = default);
    Task<bool> IsNameUniqueAsync(int roleId, string name, CancellationToken cancellationToken);
}
