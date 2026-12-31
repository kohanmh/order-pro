using OrderPro.Modules.Identity.Application.Roles.Queries.GetRole;
using OrderPro.Modules.Identity.Application.Roles.Queries.List;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.Roles.Queries.All;

namespace OrderPro.Modules.Identity.Application.Roles.Queries;

internal interface IRoleLookupQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<AllRoleItemResponse>> GetAllAsync(string? search, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<RoleUserResponse> Items)> GetRoleUsersPageAsync(int roleId, string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<RoleListRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<RoleRow?> GetDetailAsync(int id, CancellationToken cancellationToken);

    Task<(int[] PermissionIds, RolePermissionResponse[] Permissions)> GetDetailPermissionsAsync(int id, int application, CancellationToken cancellationToken);
}
