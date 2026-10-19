namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserPermissions;

internal static class UserPermissionCache
{
    internal static string Key(string identityId) => $"user-permissions:{identityId}";
}
