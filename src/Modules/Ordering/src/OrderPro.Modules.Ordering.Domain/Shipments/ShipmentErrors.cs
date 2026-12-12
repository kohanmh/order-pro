namespace OrderPro.Modules.Ordering.Domain.Shipments;

public static class ShipmentErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Shipments.IdentifiersRequired", "شناسه های مرسوله الزامی هستند.");

    public static readonly Error InvalidText =
        Error.Problem("Shipments.InvalidText", "متن مرسوله نامعتبر است.");

    public static readonly Error NotReadyToPack =
        Error.Problem("Shipments.NotReadyToPack", "مرسوله آماده بسته بندی نیست.");

    public static readonly Error NotReadyToShip =
        Error.Problem("Shipments.NotReadyToShip", "مرسوله آماده ارسال نیست.");

    public static readonly Error NotShipped =
        Error.Problem("Shipments.NotShipped", "مرسوله ارسال نشده است.");

    public static readonly Error CannotCancel =
        Error.Problem("Shipments.CannotCancel", "مرسوله قابل لغو نیست.");

    public static readonly Error InvalidQuantity =
        Error.Problem("Shipments.InvalidQuantity", "تعداد باید مثبت باشد.");

    public static readonly Error NegativePrice =
        Error.Problem("Shipments.NegativePrice", "قیمت واحد نمی تواند منفی باشد.");

    public static readonly Error AlreadyDecided =
        Error.Problem("Shipments.AlreadyDecided", "در مورد جایگزینی قبلا تصمیم گیری شده است.");

    public static readonly Error OutcomeInconsistent =
        Error.Problem("Shipments.OutcomeInconsistent", "نتیجه مرسوله با اطلاعات موجود همخوانی ندارد.");

    public static readonly Error OutcomeAlreadyRecorded =
        Error.Problem("Shipments.OutcomeAlreadyRecorded", "نتیجه مرسوله قبلا ثبت شده است.");

    public static readonly Error NegativeCost =
        Error.Problem("Shipments.NegativeCost", "هزینه واحد نمی تواند منفی باشد.");

    public static Error NotFound(Guid shipmentId) =>
        Error.NotFound("Shipments.NotFound", $"مرسوله با شناسه {shipmentId} یافت نشد.");

    public static Error ItemNotFound(Guid shipmentItemId) =>
        Error.NotFound("Shipments.ItemNotFound", $"آیتم مرسوله با شناسه {shipmentItemId} یافت نشد.");

    public static Error SubstitutionNotFound(Guid id) =>
        Error.NotFound("Shipments.SubstitutionNotFound", $"جایگزین با شناسه {id} یافت نشد.");

    public static readonly Error RouteStopOrderMismatch =
        Error.Problem("Shipments.RouteStopOrderMismatch", "تطابق توقف مسیر با سفارش وجود ندارد.");

    public static readonly Error LineNotFound =
        Error.NotFound("Shipments.LineNotFound", "ردیف سفارش یافت نشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Shipments.ConcurrencyConflict", "مرسوله از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error Conflict =
        Error.Conflict("Shipments.Conflict", "ذخیره تغییرات مرسوله با خطا مواجه شد. لطفا دوباره تلاش کنید.");

    public static readonly Error ItemsRequired =
        Error.Problem("Shipments.ItemsRequired", "مرسوله باید بین 1 تا 500 آیتم داشته باشد.");

    public static readonly Error AllocationsInsufficient =
        Error.Problem("Shipments.AllocationsInsufficient", "تخصیص های مرسوله کافی نیستند.");

    public static readonly Error DuplicateLines =
        Error.Problem("Shipments.DuplicateLines", "ردیف های مرسوله باید یکتا باشند.");

    public static readonly Error SubstitutionNotAccepted =
        Error.Problem("Shipments.SubstitutionNotAccepted", "جایگزینی پذیرفته نشده است.");

    public static readonly Error HasExceptions =
        Error.Problem("Shipments.HasExceptions", "مرسوله دارای موارد استثنا است.");

    public static readonly Error InvalidAction =
        Error.Problem("Shipments.InvalidAction", "عملیات درخواستی برای مرسوله نامعتبر است.");

    public static readonly Error OutcomesRequired =
        Error.Problem("Shipments.OutcomesRequired", "برای هر آیتم مرسوله یک نتیجه الزامی است.");
}