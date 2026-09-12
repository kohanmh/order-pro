using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Roles;

public static class RoleErrors
{
    public static Error NotFound(int roleId) =>
    Error.NotFound("Roles.NotFound", $"The role with the identifier {roleId} not found");
}