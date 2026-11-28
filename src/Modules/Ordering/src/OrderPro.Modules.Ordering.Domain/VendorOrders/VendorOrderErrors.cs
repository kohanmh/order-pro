

namespace OrderPro.Modules.Ordering.Domain.VendorOrders;

public static class VendorOrderErrors
{
    public static readonly Error InvalidTotals =
        Error.Problem("VendorOrders.InvalidTotals", "Vendor-order totals are invalid");

    public static readonly Error InvalidTransition =
        Error.Problem("VendorOrders.InvalidTransition", "invalid_vendor_order_transition");

    public static readonly Error NegativeSubtotal =
        Error.Problem("VendorOrders.NegativeSubtotal", "Subtotal cannot be negative");

    public static Error NotFound(Guid id) =>
        Error.NotFound("VendorOrders.NotFound", $"The vendor order with the identifier {id} was not found");

    public static readonly Error OrderNotFound =
        Error.NotFound("VendorOrders.OrderNotFound", "order_not_found");

    public static readonly Error MethodNotFound =
        Error.NotFound("VendorOrders.MethodNotFound", "order_method_not_found");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorOrders.ConcurrencyConflict", "Vendor order changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("VendorOrders.Conflict", "Vendor order could not be saved");
}
