namespace OrderPro.Modules.Identity.Domain.Roles;

public interface IRoleRepository
{
    Task<IReadOnlyList<Role>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken);
    Task<Role?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(Role role);
    Task<bool> IsNameUniqueAsync(int roleId, string name, CancellationToken cancellationToken);
}