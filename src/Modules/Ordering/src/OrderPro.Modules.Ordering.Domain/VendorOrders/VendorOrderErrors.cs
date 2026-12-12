namespace OrderPro.Modules.Ordering.Domain.VendorOrders;

public static class VendorOrderErrors
{
    public static readonly Error InvalidTotals =
        Error.Problem("VendorOrders.InvalidTotals", "مجموع مبالغ سفارش تامین کننده نامعتبر است.");

    public static readonly Error InvalidTransition =
        Error.Problem("VendorOrders.InvalidTransition", "تغییر وضعیت سفارش تامین کننده نامعتبر است.");

    public static readonly Error NegativeSubtotal =
        Error.Problem("VendorOrders.NegativeSubtotal", "جمع جزء سفارش نمی تواند منفی باشد.");

    public static Error NotFound(Guid id) =>
        Error.NotFound("VendorOrders.NotFound", $"سفارش تامین کننده با شناسه {id} یافت نشد.");

    public static readonly Error OrderNotFound =
        Error.NotFound("VendorOrders.OrderNotFound", "سفارش یافت نشد.");

    public static readonly Error MethodNotFound =
        Error.NotFound("VendorOrders.MethodNotFound", "روش سفارش یافت نشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorOrders.ConcurrencyConflict", "سفارش تامین کننده از زمان بارگذاری تغییر کرده است.");

    public static readonly Error Conflict =
        Error.Conflict("VendorOrders.Conflict", "امکان ذخیره سفارش تامین کننده وجود ندارد.");
}