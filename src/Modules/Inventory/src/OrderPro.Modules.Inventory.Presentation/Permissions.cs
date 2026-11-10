namespace OrderPro.Modules.Inventory.Presentation;

internal static class Permissions
{
    internal const string GetWarehouses = "warehouses:read";
    internal const string ManageInventory = "inventory:write";

    /// <summary>Customer storefront availability (same claim as catalog browse).</summary>
    internal const string CustomerAvailabilityRead = "customer-catalog:read";
}
