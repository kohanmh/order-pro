namespace OrderPro.Modules.Identity.Domain.Roles;

public interface IRoleRepository
{
    Task<IReadOnlyList<Role>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken);
    Task<Role?> GetAsync(int id, CancellationToken cancellationToken = default);
    Task<Role?> GetWithPermissionsAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> HasAssignedUsersAsync(int roleId, CancellationToken cancellationToken = default);
    void Insert(Role role);
    void Remove(Role role);
    Task<bool> IsNameUniqueAsync(int roleId, string name, CancellationToken cancellationToken);
}
