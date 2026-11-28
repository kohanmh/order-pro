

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

    /// <summary>Customer app: cart open/items/coupons/clear.</summary>
    internal const string CustomerCartsWrite = "customer-carts:write";
    /// <summary>Customer app: checkout preview/confirm.</summary>
    internal const string CustomerCheckoutWrite = "customer-checkout:write";
    /// <summary>Customer app: own orders list/detail/baskets.</summary>
    internal const string CustomerOrdersRead = "customer-orders:read";
    /// <summary>Customer app: delivery/payment methods for checkout.</summary>
    internal const string CustomerMethodsRead = "customer-methods:read";
}
