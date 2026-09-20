namespace OrderPro.Modules.Identity.Application.Permissions.Queries.ListPermissionsGrouped;

public sealed record PermissionModuleResponse(
    string Module,
    IReadOnlyList<PermissionItemResponse> Permissions);

public sealed record PermissionItemResponse(
    int Id,
    string Name,
    string Resource);
