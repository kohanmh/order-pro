namespace OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

public static class ProductStockAlertErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("ProductStockAlerts.IdentifiersRequired", "شناسه\u200Cهای کاربر، مشتری، فروشگاه و محصول شرکت پخش الزامی هستند.");

    public static readonly Error NotPending =
        Error.Conflict("ProductStockAlerts.NotPending", "درخواست اطلاع\u200Cرسانی موجودی دیگر در وضعیت انتظار نیست.");
}
