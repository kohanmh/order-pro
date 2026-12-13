namespace OrderPro.Modules.Inventory.Domain.Lots;

public static class InventoryLotErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("InventoryLots.IdentifiersRequired", "شناسه های محفظه (Lot) الزامی هستند.");

    public static readonly Error InvalidLotNumber =
        Error.Problem("InventoryLots.InvalidLotNumber", "شماره محفظه نامعتبر است.");

    public static readonly Error ExpiryBeforeManufacture =
        Error.Problem("InventoryLots.ExpiryBeforeManufacture", "تاریخ انقضا نمی تواند قبل از تاریخ تولید باشد.");

    public static readonly Error InvalidQuantity =
        Error.Problem("InventoryLots.InvalidQuantity", "تعداد محفظه نامعتبر است.");

    public static readonly Error InvalidCost =
        Error.Problem("InventoryLots.InvalidCost", "هزینه واحد نمی تواند منفی باشد.");

    public static readonly Error TextTooLong =
        Error.Problem("InventoryLots.TextTooLong", "متن وارد شده بسیار طولانی است.");

    public static readonly Error InsufficientLotStock =
        Error.Problem("InventoryLots.InsufficientLotStock", "موجودی محفظه کافی نیست.");

    public static readonly Error InsufficientSellable =
        Error.Problem("InventoryLots.InsufficientSellable", "موجودی قابل فروش محفظه کافی نیست.");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("InventoryLots.ReleaseExceedsReserved", "مقدار آزادسازی از مقدار رزرو شده بیشتر است.");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("InventoryLots.CommitExceedsReserved", "مقدار تایید نهایی از مقدار رزرو شده بیشتر است.");

    public static readonly Error CountBelowReserved =
        Error.Problem("InventoryLots.CountBelowReserved", "تعداد شمارش شده کمتر از مقدار رزرو شده است.");

    public static readonly Error ActorRequired =
        Error.Problem("InventoryLots.ActorRequired", "شناسه کاربر انجام دهنده عملیات الزامی است.");

    public static readonly Error FefoScopeRequired =
        Error.Problem("InventoryLots.FefoScopeRequired", "شناسه های محدوده FEFO الزامی هستند.");

    public static Error NotFound(Guid lotId) =>
        Error.NotFound("InventoryLots.NotFound", $"محفظه با شناسه {lotId} یافت نشد.");

    public static readonly Error NotQuarantined =
        Error.Problem("InventoryLots.NotQuarantined", "محفظه در قرنطینه قرار ندارد.");

    public static readonly Error InvalidStatus =
        Error.Problem("InventoryLots.InvalidStatus", "وضعیت محفظه نامعتبر است.");

    public static readonly Error StockMissing =
        Error.NotFound("InventoryLots.StockMissing", "موجودی کل برای این محفظه یافت نشد.");

    public static readonly Error InspectionRequired =
        Error.Problem("InventoryLots.InspectionRequired", "ارجاع بازرسی کیفیت الزامی است.");

    public static readonly Error InspectionNotSellable =
        Error.Problem("InventoryLots.InspectionNotSellable", "بازرسی کیفیت باید وضعیت قابل فروش داشته باشد.");

    public static readonly Error ExpiredCannotRelease =
        Error.Problem("InventoryLots.ExpiredCannotRelease", "محفظه منقضی شده قابل آزادسازی نیست.");

    public static readonly Error QuarantineBalanceMismatch =
        Error.Problem("InventoryLots.QuarantineBalanceMismatch", "موجودی قرنطینه کل، محفظه را پوشش نمی دهد.");
}