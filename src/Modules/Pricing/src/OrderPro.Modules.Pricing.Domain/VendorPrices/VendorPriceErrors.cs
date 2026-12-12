namespace OrderPro.Modules.Pricing.Domain.VendorPrices;

public static class VendorPriceErrors
{
    public static Error NotFound(Guid vendorPriceId) =>
        Error.NotFound("VendorPrices.NotFound", $"قیمت تامین کننده با شناسه {vendorPriceId} یافت نشد.");

    public static readonly Error VendorProductRequired =
        Error.Problem("VendorPrices.VendorProductRequired", "شناسه محصول تامین کننده الزامی است.");

    public static readonly Error StoreRequiresCustomer =
        Error.Problem("VendorPrices.StoreRequiresCustomer", "قیمت اختصاصی فروشگاه باید مشتری صاحب آن را نیز مشخص کند.");

    public static readonly Error InvalidMinimumQuantity =
        Error.Problem("VendorPrices.InvalidMinimumQuantity", "حداقل تعداد سفارش باید حداقل 1 باشد.");

    public static readonly Error NegativePrice =
        Error.Problem("VendorPrices.NegativePrice", "قیمت نمی تواند منفی باشد.");

    public static readonly Error NegativeUnitCost =
        Error.Problem("VendorPrices.NegativeUnitCost", "بهای تمام شده واحد نمی تواند منفی باشد.");

    public static readonly Error MonetaryValueTooLarge =
        Error.Problem("VendorPrices.MonetaryValueTooLarge", "مقادیر پولی باید در قالب decimal(15,2) جای بگیرند.");

    public static readonly Error InvalidValidityWindow =
        Error.Problem("VendorPrices.InvalidValidityWindow", "پایان اعتبار قیمت باید بعد از شروع آن باشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorPrices.ConcurrencyConflict", "قیمت تامین کننده از زمان بارگذاری تغییر کرده است.");

    public static readonly Error EmptySelection =
        Error.Problem("VendorPrices.EmptySelection", "حداقل یک قیمت تامین کننده را انتخاب کنید.");

    public static readonly Error AlreadyExists =
        Error.Conflict("VendorPrices.AlreadyExists", "قیمت تامین کننده از قبل وجود دارد.");
}