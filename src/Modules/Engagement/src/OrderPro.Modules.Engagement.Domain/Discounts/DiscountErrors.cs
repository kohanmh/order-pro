namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountErrors
{
    public static Error NotFound(Guid discountId) =>
        Error.NotFound("Discounts.NotFound", $"تخفیف با شناسه {discountId} یافت نشد.");

    public static readonly Error InvalidScheme =
        Error.Problem("Discounts.InvalidScheme", "طرح تخفیف نامعتبر است.");

    public static readonly Error InvalidVolumeScheme =
        Error.Problem("Discounts.InvalidVolumeScheme", "طرح تخفیف حجمی نامعتبر است و محاسبه مالی قابل اعتماد نیست.");

    public static readonly Error InvalidText =
        Error.Problem("Discounts.InvalidText", "متن الزامی نامعتبر است.");

    public static readonly Error InvalidQuantityCapacity =
        Error.Problem("Discounts.InvalidQuantityCapacity", "ظرفیت تعدادی تخفیف نامعتبر است.");

    public static readonly Error CapacityExhausted =
        Error.Conflict("Discounts.CapacityExhausted", "ظرفیت تخفیف به پایان رسیده است.");

    public static readonly Error ReservationInvalid =
        Error.Problem("Discounts.ReservationInvalid", "رزرو تخفیف نامعتبر است.");

    public static readonly Error InvalidPaymentMethod =
        Error.Problem("Discounts.InvalidPaymentMethod", "روش پرداخت فقط برای تخفیف های پرداخت معتبر و الزامی است.");

    public static readonly Error QuantityCapacityProductOnly =
        Error.Problem("Discounts.QuantityCapacityProductOnly", "ظرفیت تعدادی تخفیف فقط برای تخفیف های محصول معتبر است.");

    public static readonly Error InvalidTier =
        Error.Problem("Discounts.InvalidTier", "قالب یا بازه تعداد پله تخفیف نامعتبر است.");

    public static readonly Error InvalidQuantityUnit =
        Error.Problem("Discounts.InvalidQuantityUnit", "واحد تعداد تخفیف نامعتبر است.");

    public static readonly Error InvalidMinDistinctProducts =
        Error.Problem("Discounts.InvalidMinDistinctProducts", "حداقل تعداد اقلام متفاوت باید عدد صحیح بزرگ\u200Cتر از صفر باشد.");

    public static readonly Error InvalidMaxDistinctProducts =
        Error.Problem("Discounts.InvalidMaxDistinctProducts", "حداکثر تعداد اقلام متفاوت باید عدد صحیح بزرگ\u200Cتر از صفر باشد.");

    public static readonly Error DistinctProductsMinExceedsMax =
        Error.Problem("Discounts.DistinctProductsMinExceedsMax", "حداقل تعداد اقلام متفاوت نمی\u200Cتواند بیشتر از حداکثر باشد.");

    public static readonly Error MinDistinctProductsExceedTierProducts =
        Error.Problem("Discounts.MinDistinctProductsExceedTierProducts", "حداقل تعداد اقلام متفاوت از تعداد کالاهای این پله بیشتر است.");

    public static readonly Error NoneBasisRequiresDistinctBounds =
        Error.Problem("Discounts.NoneBasisRequiresDistinctBounds", "برای پله صرفاً سطری، حداقل یا حداکثر تعداد اقلام را مشخص کنید.");

    public static readonly Error NoneBasisMustOmitPurchaseBounds =
        Error.Problem("Discounts.NoneBasisMustOmitPurchaseBounds", "برای پله صرفاً سطری نباید حداقل یا حداکثر خرید ارسال شود.");

    public static readonly Error PurchaseBoundsRequired =
        Error.Problem("Discounts.PurchaseBoundsRequired", "برای این مبنای خرید، حداقل یا حداکثر خرید معتبر را مشخص کنید.");

    public static readonly Error InvalidComboRules =
        Error.Problem("Discounts.InvalidComboRules", "قواعد تخفیف ترکیبی نامعتبر است.");

    public static readonly Error InvalidProductQuantityBound =
        Error.Problem("Discounts.InvalidProductQuantityBound", "حداقل و حداکثر تعداد کالا باید عدد صحیح مثبت باشد.");

    public static readonly Error ProductQuantityMinExceedsMax =
        Error.Problem("Discounts.ProductQuantityMinExceedsMax", "حداقل تعداد نمی\u200Cتواند بیشتر از حداکثر تعداد باشد.");

    public static readonly Error DuplicateTierProduct =
        Error.Problem("Discounts.DuplicateTierProduct", "این کالا قبلاً به پله اضافه شده است.");

    public static readonly Error TierRequiresEffectiveCondition =
        Error.Problem("Discounts.TierRequiresEffectiveCondition", "حداقل یک شرط برای این پله تعریف کنید.");

    public static readonly Error InvalidCartonPrecision =
        Error.Problem("Discounts.InvalidCartonPrecision", "تعداد کارتن حداکثر می\u200Cتواند شش رقم اعشار داشته باشد.");

    public static readonly Error QuantityMustBeWhole =
        Error.Problem("Discounts.QuantityMustBeWhole", "تعداد قوطی باید عدد صحیح باشد.");

    public static readonly Error LegacyTierContractRejected =
        Error.Problem("Discounts.LegacyTierContractRejected", "قرارداد قدیمی مبنای محاسبه دیگر پذیرفته نمی\u200Cشود. شرایط پله را با فیلدهای حداقل و حداکثر مستقل ارسال کنید.");

    public static readonly Error RequiredProductsExceedMaxDistinct =
        Error.Problem("Discounts.RequiredProductsExceedMaxDistinct", "تعداد کالاهای اجباری از حداکثر تعداد کالاهای مجاز این پله بیشتر است.");

    public static readonly Error RequiredProductMinimumsExceedTierQuantity =
        Error.Problem("Discounts.RequiredProductMinimumsExceedTierQuantity", "مجموع حداقل تعداد کالاهای اجباری از حداکثر تعداد قوطی این پله بیشتر است.");

    public static readonly Error ProductCeilingsBelowTierMinimum =
        Error.Problem("Discounts.ProductCeilingsBelowTierMinimum", "مجموع سقف تعداد کالاها از حداقل تعداد قوطی این پله کمتر است.");

    public static readonly Error DistinctBoundExceedsTierProducts =
        Error.Problem("Discounts.DistinctBoundExceedsTierProducts", "حداقل یا حداکثر تعداد کالاهای متمایز نمی\u200Cتواند از تعداد کالاهای پله بیشتر باشد.");

    public static readonly Error InvalidUsageSource =
        Error.Problem("Discounts.InvalidUsageSource", "دقیقا یک منبع تخفیف الزامی است.");

    public static readonly Error InvalidUsageAmount =
        Error.Problem("Discounts.InvalidUsageAmount", "مبلغ استفاده از تخفیف نامعتبر است.");

    public static readonly Error InvalidLines =
        Error.Problem("Discounts.InvalidLines", "ردیف های تخفیف نامعتبر هستند.");

    public static readonly Error InvalidPreview =
        Error.Problem("Discounts.InvalidPreview", "ورودی پیش نمایش محصول نامعتبر است.");

    public static readonly Error StoreScopeRequired =
        Error.Problem("Discounts.StoreScopeRequired", "محدوده مشتری و فروشگاه الزامی است.");

    public static readonly Error StoreNotAllowed =
        Error.Forbidden("Discounts.StoreNotAllowed", "فروشگاه برای این مشتری قابل دسترسی نیست.");

    public static readonly Error CustomerNotFound =
        Error.NotFound("Discounts.CustomerNotFound", "مشتری یافت نشد.");

    public static readonly Error AudienceUnavailable =
        Error.Problem("Discounts.AudienceUnavailable", "مخاطب تخفیف قابل تعیین نبود.");

    public static readonly Error SupplyUnavailable =
        Error.Problem("Discounts.SupplyUnavailable", "محدوده عرضه فروشگاه قابل تعیین نبود. دوباره تلاش کنید.");

    public static readonly Error AmbiguousVendorBranch =
        Error.Problem("Discounts.AmbiguousVendorBranch", "برای یک شرکت پخش بیش از یک شعبه فعال در این فروشگاه وجود دارد.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Discounts.CodeAlreadyExists", "کد تخفیف از قبل وجود دارد.");

    public static readonly Error StorageSchemaOutOfDate =
        Error.Failure("Discounts.StorageSchemaOutOfDate", "ساختار (Schema) دیتابیس تخفیف به روز نیست.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Discounts.ConcurrencyConflict", "تخفیف از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Discounts.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error InvalidQuoteSize =
        Error.Problem("Discounts.InvalidQuoteSize", "اندازه استعلام قیمت تخفیف نامعتبر است.");

    public static readonly Error InvalidTargeting =
        Error.Problem("Discounts.InvalidTargeting", "شناسه هدف تخفیف نامعتبر است.");

    public static readonly Error InvalidImagePath =
        Error.Problem("Discounts.InvalidImagePath", "مسیر تصویر نامعتبر است.");

    public static readonly Error ImageNotFound =
        Error.NotFound("Discounts.ImageNotFound", "تصویر بارگذاری شده یافت نشد.");

    public static Error ProductNotFound(Guid productId) =>
        Error.Problem("Discounts.ProductNotFound", $"کالای انتخاب شده در کاتالوگ یافت نشد ({productId}).");

    public static Error ProductVendorUnknown(Guid productId, string productName) =>
        Error.Problem("Discounts.ProductVendorUnknown", string.IsNullOrWhiteSpace(productName) ? $"مالکیت شرکت پخش برای کالا ({productId}) در کاتالوگ مشخص نیست." : $"مالکیت شرکت پخش برای کالای «{productName}» در کاتالوگ مشخص نیست.");

    public static Error ProductVendorMismatch(Guid productId, string productName) =>
        Error.Problem("Discounts.ProductVendorMismatch", string.IsNullOrWhiteSpace(productName) ? $"کالا ({productId}) با شرکت پخش هدف طرح سازگار نیست." : $"کالای «{productName}» با شرکت پخش هدف طرح سازگار نیست.");

    public static Error ComboProductsMustShareVendor(Guid productId, string productName) =>
        Error.Problem("Discounts.ComboProductsMustShareVendor", string.IsNullOrWhiteSpace(productName) ? $"در طرح ترکیبی همه کالاها باید متعلق به یک شرکت پخش باشند. کالا ({productId}) با بقیه سازگار نیست." : $"در طرح ترکیبی همه کالاها باید متعلق به یک شرکت پخش باشند. کالای «{productName}» با بقیه سازگار نیست.");

    public static Error VolumeProductsMustShareVendor(Guid productId, string productName) =>
        Error.Problem(
            "Discounts.VolumeProductsMustShareVendor",
            string.IsNullOrWhiteSpace(productName)
                ? $"تمام کالاهای این طرح باید متعلق به یک شرکت پخش باشند. کالا ({productId}) با بقیه سازگار نیست."
                : $"تمام کالاهای این طرح باید متعلق به یک شرکت پخش باشند. کالای «{productName}» ({productId}) با بقیه سازگار نیست.");

    public static readonly Error VolumeGiftVendorMismatch =
        Error.Problem("Discounts.VolumeGiftVendorMismatch", "شرکت پخش کالای جایزه با شرکت پخش طرح مطابقت ندارد.");

    public static readonly Error ProductMissingFromCatalog =
        Error.Problem("Discounts.ProductNotFound", "کالای انتخاب\u200Cشده در سیستم تعریف نشده است.");

    public static readonly Error ProductVendorMissing =
        Error.Problem("Discounts.ProductVendorUnknown", "کالای انتخاب\u200Cشده فاقد شرکت پخش معتبر است.");

    public static Error InvalidCartonPackaging(string productNames) =>
        Error.Problem(
            "Discounts.InvalidCartonPackaging",
            string.IsNullOrWhiteSpace(productNames)
                ? "تعداد در کارتن کالاهای پله کارتنی نامعتبر است."
                : $"تعداد در کارتن این کالاها نامعتبر است: {productNames}");

    public static readonly Error InvalidAllocation =
    Error.Problem("Discounts.InvalidAllocation", "تخصیص تخفیف نامعتبر است.");

    public static Error UsageNotFound(Guid usageId) =>
        Error.NotFound("Discounts.UsageNotFound", $"استفاده از تخفیف با شناسه {usageId} یافت نشد.");

    public static readonly Error AllocationConflict =
        Error.Conflict("Discounts.AllocationConflict", "تخصیص تخفیف با یک دفتر کل موجود تداخل دارد.");

    public static readonly Error AllocationDoesNotReconcile =
        Error.Problem("Discounts.AllocationDoesNotReconcile", "تخصیص تخفیف با سایر اطلاعات مطابقت ندارد.");

    public static readonly Error UsageSourceMissing =
        Error.Problem("Discounts.UsageSourceMissing", "منبع استفاده از تخفیف یافت نشد.");

    public static readonly Error OrderItemOrderMismatch =
        Error.Problem("Discounts.OrderItemOrderMismatch", "یک یا چند قلم سفارش به سفارش مربوط به استفاده از تخفیف تعلق ندارند.");
}
