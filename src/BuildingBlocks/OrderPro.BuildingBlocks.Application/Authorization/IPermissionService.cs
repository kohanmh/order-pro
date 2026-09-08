using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Authorization;

public interface IPermissionService
{
    Task<Result<PermissionsResponse>> GetUserPermissionsAsync(string identityId);
}

