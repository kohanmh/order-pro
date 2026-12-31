using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.Permissions;

public interface IPermissionCommandRepository : IGenericCommandRepository<Permission, int>
{
    Task<List<Permission>> GetByIdsAsync(List<int> ids, CancellationToken cancellationToken);
}