using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Domain.Permissions;

public interface IPermissionRepository
{
    Task<List<Permission>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken);
}