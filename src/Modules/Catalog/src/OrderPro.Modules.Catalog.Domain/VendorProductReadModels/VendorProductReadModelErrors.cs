namespace OrderPro.Modules.Catalog.Domain.VendorProductReadModels;

public static class VendorProductReadModelErrors
{
    public static Error NotFound(Guid vendorProductId) =>
        Error.NotFound("VendorProductReadModels.NotFound", $"مدل خواندنی محصول تامین کننده با شناسه {vendorProductId} یافت نشد.");

    public static readonly Error Conflict =
        Error.Conflict("VendorProductReadModels.Conflict", "تداخل در مدل خواندنی محصول تامین کننده.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorProductReadModels.ConcurrencyConflict", "مدل خواندنی محصول تامین کننده از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");
}