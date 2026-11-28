
namespace OrderPro.Modules.Identity.Domain.Permissions;

public interface IPermissionRepository
{
    Task<List<Permission>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken);
}