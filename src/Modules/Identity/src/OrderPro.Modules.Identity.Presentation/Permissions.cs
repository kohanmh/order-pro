namespace OrderPro.Modules.Identity.Presentation;

internal static class PermissionCode
{
    internal const string GetUser = "users-read";
    internal const string ModifyUser = "users-update";
    internal const string RuntimeSettingsRead = "runtime-settings-read";
    internal const string RuntimeSettingsManage = "runtime-settings-manage";

    /// <summary>Customer app gate — required for customer client.</summary>
    internal const string CustomerAppAccess = "customer-app:access";
    /// <summary>Visitor / seller app gate.</summary>
    internal const string VisitorAppAccess = "visitor-app:access";
    /// <summary>Customer app: list/approve/revoke own devices.</summary>
    internal const string CustomerDevicesWrite = "customer-devices:write";
    /// <summary>Customer app: push subscribe/unsubscribe.</summary>
    internal const string CustomerPushWrite = "customer-push:write";
}
