namespace OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

public static class ProductStockAlertErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("ProductStockAlerts.IdentifiersRequired", "شناسه\u200Cهای کاربر، مشتری، فروشگاه و محصول شرکت پخش الزامی هستند.");

    public static readonly Error NotPending =
        Error.Conflict("ProductStockAlerts.NotPending", "درخواست اطلاع\u200Cرسانی موجودی دیگر در وضعیت انتظار نیست.");

    public static readonly Error StoreUnavailable =
        Error.Forbidden("ProductStockAlerts.StoreUnavailable", "به فروشگاه انتخاب شده دسترسی ندارید.");

    public static readonly Error OfferUnavailable =
        Error.NotFound("ProductStockAlerts.OfferUnavailable", "این محصول برای فروشگاه شما در شرکت پخش فعال نیست یا امکان سفارش آن وجود ندارد.");

    public static readonly Error AlreadyAvailable =
        Error.Conflict("ProductStockAlerts.AlreadyAvailable", "این محصول برای فروشگاه قابل سفارش است.");

    public static readonly Error AlreadyRequested =
        Error.Conflict("ProductStockAlerts.AlreadyRequested", "درخواست اطلاع\u200Cرسانی موجودی برای این محصول قبلاً ثبت شده است.");

    public static readonly Error SaveConflict =
        Error.Conflict("ProductStockAlerts.SaveConflict", "ثبت درخواست با تداخل مواجه شد. دوباره تلاش کنید.");
}
