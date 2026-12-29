

namespace OrderPro.Modules.Ordering.Domain;

public static class OrderingErrors
{
    public static readonly Error ActorRequired =
        Error.Failure("Ordering.ActorRequired", "شناسه یکتای کاربر الزامی است.");

    public static readonly Error BearerRequired =
        Error.Failure("Ordering.BearerRequired", "توکن احراز هویت الزامی است.");

    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Ordering.IdempotencyKeyRequired", "کلید یکتای درخواست (Idempotency Key) نامعتبر است.");

    public static readonly Error IdempotencyKeyTooLong =
        Error.Problem("Ordering.IdempotencyKeyTooLong", "طول کلید یکتای درخواست بیش از حد مجاز است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Ordering.IdempotencyConflict", "درخواست تکراری با داده های متفاوت ارسال شده است.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Ordering.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Ordering.ConcurrencyConflict", "داده ها از زمان بارگذاری تغییر کرده اند. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error Conflict =
        Error.Conflict("Ordering.Conflict", "ذخیره تغییرات با خطا مواجه شد. لطفا دوباره تلاش کنید.");

    public static readonly Error DiscountQuoteFailed =
        Error.Problem("Ordering.DiscountQuoteFailed", "محاسبه تخفیف با خطا مواجه شد.");

    public static readonly Error DiscountQuoteTimedOut =
        Error.Problem("Ordering.DiscountQuoteTimedOut", "محاسبه تخفیف در زمان مجاز پاسخ نداد.");

    public static readonly Error DiscountQuoteHttpFailed =
        Error.Problem("Ordering.DiscountQuoteHttpFailed", "محاسبه تخفیف پاسخ ناموفق داشت.");

    public static readonly Error DiscountQuoteIncomplete =
        Error.Problem("Ordering.DiscountQuoteIncomplete", "پاسخ محاسبه تخفیف ناقص بود.");

    public static readonly Error DiscountQuoteUnauthorized =
        Error.Failure("Ordering.DiscountQuoteUnauthorized", "برای محاسبه تخفیف دسترسی لازم است. دوباره وارد شوید.");

    public static readonly Error DiscountReservationFailed =
        Error.Problem("Ordering.DiscountReservationFailed", "رزرو تخفیف با خطا مواجه شد.");

    public static readonly Error DiscountReleaseFailed =
        Error.Problem("Ordering.DiscountReleaseFailed", "آزادسازی تخفیف با خطا مواجه شد.");

    public static readonly Error DiscountCommitFailed =
        Error.Problem("Ordering.DiscountCommitFailed", "ثبت نهایی تخفیف با خطا مواجه شد.");

    public static readonly Error PricingQuoteFailed =
        Error.Problem("Ordering.PricingQuoteFailed", "دریافت پیشنهاد قیمت با خطا مواجه شد.");

    public static readonly Error ProductOfferResolutionFailed =
        Error.Problem("Ordering.ProductOfferResolutionFailed", "تعیین پیشنهاد قیمت برای محصول با خطا مواجه شد.");

    public static readonly Error SuggestionExpired =
        Error.Problem("Suggestions.Expired", "این پیشنهاد تخفیف دیگر معتبر نیست. پیشنهاد تازه دریافت کنید.");

    public static readonly Error SuggestionCartVersionChanged =
        Error.Conflict("Suggestions.CartVersionChanged", "سبد خرید از زمان پیشنهاد تغییر کرده است. پیشنهاد را دوباره دریافت کنید.");

    public static readonly Error SuggestionProductUnavailable =
        Error.Problem("Suggestions.ProductUnavailable", "یکی از کالاهای پیشنهاد دیگر قابل سفارش نیست. هیچ کالایی به سبد اضافه نشد.");

    public static readonly Error SuggestionStockInsufficient =
        Error.Problem("Suggestions.StockInsufficient", "موجودی یکی از کالاهای پیشنهاد کافی نیست. هیچ کالایی به سبد اضافه نشد.");

    public static readonly Error SuggestionPriceChanged =
        Error.Problem("Suggestions.PriceChanged", "قیمت یکی از کالاهای پیشنهاد تغییر کرده است. پیشنهاد را دوباره دریافت کنید.");

    public static readonly Error SuggestionInvalidBranch =
        Error.Problem("Suggestions.InvalidBranch", "شعبه پیشنهاد با سبد خرید سازگار نیست.");

    public static readonly Error SuggestionInvalidQuantity =
        Error.Problem("Suggestions.InvalidQuantity", "تعداد یکی از کالاهای پیشنهاد معتبر نیست. هیچ کالایی به سبد اضافه نشد.");

    public static readonly Error CatalogFactsFailed =
        Error.Problem("Ordering.CatalogFactsFailed", "دریافت اطلاعات تخفیف از کاتالوگ با خطا مواجه شد.");

    public static readonly Error CustomerFactsFailed =
        Error.Problem("Ordering.CustomerFactsFailed", "دریافت اطلاعات تخفیف مشتری با خطا مواجه شد.");

    public static readonly Error CatalogStoreRequired =
        Error.Problem("Ordering.CatalogStoreRequired", "اطلاعات فروشگاه برای بررسی کاتالوگ الزامی است.");

    public static readonly Error PaymentMethodRequired =
        Error.Problem("Ordering.PaymentMethodRequired", "انتخاب روش پرداخت الزامی است.");

    public static readonly Error PaymentMethodUnavailable =
        Error.Problem("Ordering.PaymentMethodUnavailable", "روش پرداخت انتخابی در دسترس نیست.");

    public static readonly Error DeliveryMethodRequired =
        Error.Problem("Ordering.DeliveryMethodRequired", "انتخاب روش تحویل الزامی است.");

    public static readonly Error DeliveryMethodUnavailable =
        Error.Problem("Ordering.DeliveryMethodUnavailable", "روش تحویل انتخابی در دسترس نیست.");

    public static readonly Error PaymentNotAllowedForProducts =
        Error.Problem("Ordering.PaymentNotAllowedForProducts", "روش پرداخت انتخابی برای محصولات این سبد مجاز نیست.");

    public static readonly Error DeliveryNotAllowedForProducts =
        Error.Problem("Ordering.DeliveryNotAllowedForProducts", "روش تحویل انتخابی برای محصولات این سبد مجاز نیست.");

    public static readonly Error PaymentNotAllowedForStore =
        Error.Problem("Ordering.PaymentNotAllowedForStore", "روش پرداخت انتخابی برای این فروشگاه مجاز نیست.");

    public static readonly Error DeliveryNotAllowedForStore =
        Error.Problem("Ordering.DeliveryNotAllowedForStore", "روش تحویل انتخابی برای این فروشگاه مجاز نیست.");

    public static readonly Error PaymentNotSupportedByVendor =
        Error.Problem("Ordering.PaymentNotSupportedByVendor", "تامین کننده از روش پرداخت انتخابی پشتیبانی نمی کند.");

    public static readonly Error DeliveryNotSupportedByVendor =
        Error.Problem("Ordering.DeliveryNotSupportedByVendor", "تامین کننده از روش تحویل انتخابی پشتیبانی نمی کند.");

    public static readonly Error DiscountAllocationInvalid =
        Error.Problem("Ordering.DiscountAllocationInvalid", "تخصیص تخفیف به محصولات نامعتبر است.");

    public static readonly Error DiscountTotalsMismatch =
        Error.Problem("Ordering.DiscountTotalsMismatch", "مجموع مبالغ تخفیف محاسبه شده مطابقت ندارد.");

    public static readonly Error CouponLimitReached =
        Error.Problem("Ordering.CouponLimitReached", "سقف مجاز استفاده از این کد تخفیف به پایان رسیده است.");

    public static readonly Error CouponNotEligible =
        Error.Problem("Ordering.CouponNotEligible", "شما واجد شرایط استفاده از این کد تخفیف نیستید.");

    public static readonly Error CouponCodeInvalid =
        Error.Problem("Ordering.CouponCodeInvalid", "کد تخفیف وارد شده معتبر نیست.");

    public static readonly Error VendorInvalid =
        Error.Problem("Ordering.VendorInvalid", "شناسه تامین کننده نامعتبر است.");

    public static readonly Error ProductLinesInvalid =
        Error.Problem("Ordering.ProductLinesInvalid", "اطلاعات محصولات در سبد خرید نامعتبر است.");

    public static readonly Error ExternalCallFailed =
        Error.Problem("Ordering.ExternalCallFailed", "ارتباط با سرویس های خارجی با خطا مواجه شد.");

    public static readonly Error VolumeGiftChoiceInvalid =
        Error.Problem("Ordering.VolumeGiftChoiceInvalid", "انتخاب جایزه با این سبد و پله همخوان نیست.");

    public static readonly Error VolumeGiftSelectionRequired =
        Error.Problem("Ordering.VolumeGiftSelectionRequired", "قبل از ثبت سفارش یکی از گزینه های جایزه را انتخاب کنید.");

    public static readonly Error VolumeGiftWaiverRequired =
        Error.Problem("Ordering.VolumeGiftWaiverRequired", "به پله جایزه رسیده اید، اما فعلا هیچ یک از گزینه های جایزه موجود نیست.");

    public static readonly Error VolumeGiftSelectionStale =
        Error.Problem("Ordering.VolumeGiftSelectionStale", "گزینه انتخاب شده دیگر موجود نیست. گزینه دیگری انتخاب کنید.");

    public static readonly Error VolumeGiftInventoryFailed =
        Error.Problem("Ordering.VolumeGiftInventoryFailed", "بررسی موجودی جایزه ناموفق بود. دوباره تلاش کنید.");
}
