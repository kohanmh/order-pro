using MediatR;
using OrderPro.BuildingBlocks.Application.Authorization;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;

namespace OrderPro.Modules.Identity.Infrastructure.Authorization;

internal sealed class PermissionService(ISender sender) : IPermissionService
{
    public async Task<Result<PermissionsResponse>> GetUserPermissionsAsync(string identityId)
    {
        return await sender.Send(new GetUserPermissionsQuery(identityId));
    }
}