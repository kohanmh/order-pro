namespace OrderPro.Modules.Identity.Application.Roles.Queries.List;

public sealed record RoleItemResponse(
    int Id,
    string Name,
    bool IsActive,
    int UserCount,
    string Application,
    bool IsSystemic);