namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRole;

public sealed record RoleDetailResponse(
    int Id,
    string Name,
    string Application,
    IReadOnlyList<int> PermissionIds,
    IReadOnlyList<RolePermissionResponse> Permissions);

public sealed record RolePermissionResponse(
    int Id,
    string Name);
