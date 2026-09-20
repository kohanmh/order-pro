using System;
using System.Collections.Generic;
using System.Text;

namespace OrderPro.Modules.Identity.Application.Common;

internal static class DatabaseObjects
{
    internal const string IdentitySchema = "[identity]";

    internal const string UsersTable = $"{IdentitySchema}.Users";
    internal const string RolesTable = $"{IdentitySchema}.Roles";
    internal const string PermissionsTable = $"{IdentitySchema}.Permissions";
    internal const string UserRolesTable = $"{IdentitySchema}.UserRoles";
    internal const string RolePermissionsTable = $"{IdentitySchema}.RolePermissions";
}
