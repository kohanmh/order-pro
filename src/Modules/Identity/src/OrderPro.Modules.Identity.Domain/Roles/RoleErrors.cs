using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Roles;

public static class RoleErrors
{
    public static Error NotFound(int roleId) =>
        Error.NotFound("Roles.NotFound", $"The role with the identifier {roleId} not found");
    public static Error NameAlreadyExists(string name) =>
        Error.Conflict("Roles.NameAlreadyExists", $"The role name '{name}' is already in use by another role");

    public static Error PermissionsNotFound(List<int> permissionIds) =>
        Error.Problem("Roles.PermissionsNotFound", $"The following permission IDs do not exist: {string.Join(", ", permissionIds)}");
}