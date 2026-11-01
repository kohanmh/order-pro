namespace OrderPro.Modules.Identity.Application.Permissions.Queries.All;

public sealed record PermissionModuleResponse(
    string Resource,
    string ResourceFa,
    int Application,
    IReadOnlyList<PermissionItemResponse> Permissions);

public sealed record PermissionItemResponse(
    int Id,
    string Name,
    string DisplayNameFa);
