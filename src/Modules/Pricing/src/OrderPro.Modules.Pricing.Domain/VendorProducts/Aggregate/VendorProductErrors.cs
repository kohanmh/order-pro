namespace OrderPro.Modules.Pricing.Domain.VendorProducts;

public static class VendorProductErrors
{
    public static Error NotFound(Guid vendorProductId) =>
        Error.NotFound("VendorProducts.NotFound", $"محصول تامین کننده با شناسه {vendorProductId} یافت نشد.");

    public static Error CatalogProductNotFound(Guid productId) =>
        Error.NotFound(
            "VendorProducts.CatalogProductNotFound",
            $"محصول کاتالوگ با شناسه {productId} یافت نشد.");

    public static readonly Error ProductVendorMismatch =
        Error.Problem("VendorProducts.ProductVendorMismatch", "تامین کننده محصول با شعبه تامین کننده مطابقت ندارد.");

    public static readonly Error IdentifiersRequired =
        Error.Problem("VendorProducts.IdentifiersRequired", "شناسه های شعبه تامین کننده و محصول الزامی هستند.");

    public static readonly Error InvalidMinimumQuantity =
        Error.Problem("VendorProducts.InvalidMinimumQuantity", "حداقل تعداد سفارش باید حداقل 1 باشد.");

    public static readonly Error InvalidProductMinimum =
        Error.Problem("VendorProducts.InvalidProductMinimum", "حداقل تعداد محصول باید حداقل 1 باشد.");

    public static readonly Error InvalidPackSize =
        Error.Problem("VendorProducts.InvalidPackSize", "تعداد در بسته باید حداقل 1 باشد.");

    public static readonly Error NoPackMultipleInRange =
        Error.Problem(
            "VendorProducts.NoPackMultipleInRange",
            "حداقل سفارش تامین کننده هیچ مضربی از بسته را در محدوده حداکثر محصول باقی نمی گذارد.");

    public static readonly Error AlreadyExists =
        Error.Conflict("VendorProducts.AlreadyExists", "محصول تامین کننده برای این شعبه از قبل وجود دارد.");

    public static readonly Error InvalidCursor =
        Error.Problem("VendorProducts.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorProducts.ConcurrencyConflict", "محصول تامین کننده از زمان بارگذاری تغییر کرده است.");

    public static readonly Error EmptySelection =
        Error.Problem("VendorProducts.EmptySelection", "حداقل یک محصول تامین کننده را انتخاب کنید.");
}