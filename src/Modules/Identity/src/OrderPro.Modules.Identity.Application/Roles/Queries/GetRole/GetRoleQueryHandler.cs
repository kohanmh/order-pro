using OrderPro.Modules.Identity.Application.Roles.Queries;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRole;

internal sealed class GetRoleQueryHandler(IRoleLookupQueryRepository queries)
    : IQueryHandler<GetRoleQuery, RoleDetailResponse>
{
    public async Task<Result<RoleDetailResponse>> Handle(GetRoleQuery request, CancellationToken cancellationToken)
    {



        RoleRow? role = await queries.GetDetailAsync(request.Id, cancellationToken);
        if (role is null)
        {
            return Result.Failure<RoleDetailResponse>(RoleErrors.NotFound(request.Id));
        }

        // ApplicationType.All (0) = Super User: expose every permission in role details.


        (int[] permissionIds, RolePermissionResponse[] permissions) = await queries.GetDetailPermissionsAsync(request.Id, role.Application, cancellationToken);

        return new RoleDetailResponse(
            role.Id,
            role.Name,
            ((ApplicationType)role.Application).ToString(),
            permissionIds,
            permissions);
    }

}

internal sealed record RoleRow(int Id, string Name, int Application);
