using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Presentation;

internal static class Permissions
{
    internal const string Read = CustomerDirectoryPermissions.Read;
    internal const string Manage = "customers-manage";
    internal const string Credit = "customers-credit";
    internal const string Access = "customers-access";
    internal const string Geography = "customers-geography";
    internal const string MasterData = CustomerDirectoryPermissions.MasterData;
    internal const string Import = "customers-import";
    internal const string Export = "customers-export";

    /// <summary>Customer app: me/customers, stores, orderable branches.</summary>
    internal const string CustomerProfileRead = CustomerDirectoryPermissions.ProfileRead;
}
