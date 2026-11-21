using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Infrastructure.Permissions.Configurations;

namespace OrderPro.Modules.Identity.Infrastructure.Roles.Configurations;

internal static class RolePermissionSeedData
{
    private const int SuperUserRoleId = 1;
    private const int AdminRoleId = 2;
    private const int CustomerRoleId = 3;
    private const int VisitorRoleId = 4;
    private const int DriverRoleId = 5;

    internal static object[] All { get; } = Build();

    private static object[] Build()
    {
        var rows = new List<object>();
        foreach ((int permissionId, ApplicationType application) in PermissionSeedData.Entries)
        {
            rows.Add(Link(SuperUserRoleId, permissionId));

            int? appRoleId = application switch
            {
                ApplicationType.Admin => AdminRoleId,
                ApplicationType.Customer => CustomerRoleId,
                ApplicationType.Visitor => VisitorRoleId,
                ApplicationType.Driver => DriverRoleId,
                _ => null
            };

            if (appRoleId is int roleId)
            {
                rows.Add(Link(roleId, permissionId));
            }
        }

        return [.. rows];
    }

    private static object Link(int roleId, int permissionId) =>
        new
        {
            RoleId = roleId,
            PermissionId = permissionId
        };
}
