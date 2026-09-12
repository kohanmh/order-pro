namespace OrderPro.Modules.Identity.Domain.Roles;

public interface IRoleRepository
{
    Task<Role?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(Role role);
}