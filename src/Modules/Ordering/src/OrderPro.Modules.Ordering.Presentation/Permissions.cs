namespace OrderPro.Modules.Ordering.Presentation;

internal static class Permissions
{
    internal const string GetOrders = "orders-read";
    internal const string TransitionOrders = "orders-transition";
    internal const string ManageRoutes = "routes-manage";
    internal const string ManageShipments = "shipments-manage";
    internal const string ManageReturns = "returns-manage";
    internal const string ManageSettlements = "settlements-manage";
    internal const string ManageSettings = "ordering-settings";
    internal const string ManageOrdering = "ordering-admin";
    /// <summary>Driver mobile APIs under /v1/driver/*.</summary>
    internal const string DriverRoutes = "driver-routes";
}
