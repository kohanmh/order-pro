

namespace OrderPro.Modules.Ordering.Domain.Carts;

public static class CartErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Carts.IdentifiersRequired", "شناسه های سبد خرید الزامی هستند.");

    public static readonly Error InvalidCoupons =
        Error.Problem("Carts.InvalidCoupons", "کدهای تخفیف وارد شده معتبر نیستند.");

    public static readonly Error NegativePrice =
        Error.Problem("Carts.NegativePrice", "قیمت واحد محصول نمی تواند منفی باشد.");

    public static readonly Error VendorRequired =
        Error.Problem("Carts.VendorRequired", "شناسه تامین کننده الزامی است.");

    public static readonly Error InvalidQuoteWindow =
        Error.Problem("Carts.InvalidQuoteWindow", "زمان اعتبار پیشنهاد قیمت به پایان رسیده یا هنوز شروع نشده است.");

    public static readonly Error InvalidQuantityRules =
        Error.Problem("Carts.InvalidQuantityRules", "قوانین مربوط به تعداد محصولات نامعتبر است.");

    public static readonly Error InvalidQuantity =
        Error.Problem("Carts.InvalidQuantity", "تعداد درخواستی برای این محصول نامعتبر است.");

    public static Error NotFound(Guid cartId) =>
        Error.NotFound("Carts.NotFound", $"سبد خریدی با شناسه {cartId} یافت نشد.");

    public static readonly Error ItemNotFound =
        Error.NotFound("Carts.ItemNotFound", "محصول مورد نظر در سبد خرید یافت نشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Carts.ConcurrencyConflict", "سبد خرید از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error Conflict =
        Error.Conflict("Carts.Conflict", "ذخیره تغییرات سبد خرید با خطا مواجه شد. لطفا دوباره تلاش کنید.");

    public static readonly Error Empty =
        Error.Problem("Carts.Empty", "سبد خرید خالی است.");

    public static readonly Error OfferSnapshotIncomplete =
        Error.Problem("Carts.OfferSnapshotIncomplete", "اطلاعات کامل پیشنهاد قیمت در سبد خرید موجود نیست.");

    public static readonly Error PriceExpired =
        Error.Problem("Carts.PriceExpired", "اعتبار قیمت سبد خرید به پایان رسیده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error CartCurrencyMismatch =
        Error.Problem("Carts.CurrencyMismatch", "واحد پول سبد خرید با واحد پول محصولات انتخابی مطابقت ندارد.");

    public static readonly Error PriceChanged =
        Error.Problem("Carts.PriceChanged", "قیمت محصولات سبد خرید تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error VendorChanged =
            Error.Problem("Carts.VendorChanged", "تامین کننده پیشنهاد شده برای این محصول تغییر کرده است.");

    public static readonly Error UnsupportedCurrency =
        Error.Problem("Carts.UnsupportedCurrency", "واحد پول انتخابی برای سبد خرید پشتیبانی نمی شود.");

    public static readonly Error AmountNotRepresentable =
        Error.Problem("Carts.AmountNotRepresentable", "مبلغ محاسبه شده قابل نمایش یا پرداخت نیست.");

    public static readonly Error VendorBranchRequired =
        Error.Problem("Carts.VendorBranchRequired", "شعبه تامین کننده برای این محصول نامعتبر یا نامشخص است.");

    public static readonly Error VendorBranchInactive =
        Error.Problem("Carts.VendorBranchInactive", "شعبه فعال نیست - لطفا با مدیریت تماس بگیرید");

    public static readonly Error InvalidSuggestionBranch =
        Error.Problem("Carts.InvalidSuggestionBranch", "شعبه انتخاب\u200Cشده به این سبد و فروشگاه تعلق ندارد.");

    public static readonly Error OutOfStock =
        Error.Problem("Carts.OutOfStock", "موجودی نداریم");

    public static readonly Error InsufficientStock =
        Error.Problem("Carts.InsufficientStock", "موجودی کافی نیست");

    public static readonly Error InventoryForbidden =
        Error.Forbidden("Carts.InventoryForbidden", "دسترسی به موجودی انبار مجاز نیست");

    public static readonly Error InventoryUnavailable =
        Error.Problem("Carts.InventoryUnavailable", "سرویس موجودی در دسترس نیست");

    public static readonly Error OfferUnavailable =
        Error.Problem("Carts.OfferUnavailable", "پیشنهاد قیمت برای این محصول در حال حاضر در دسترس نیست.");
}
