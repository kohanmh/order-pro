namespace OrderPro.Modules.Identity.Application.Permissions.Queries.All;

public sealed record PermissionModuleResponse(
    string Resource,
    IReadOnlyList<PermissionItemResponse> Permissions);

public sealed record PermissionItemResponse(
    int Id,
    string Name);
