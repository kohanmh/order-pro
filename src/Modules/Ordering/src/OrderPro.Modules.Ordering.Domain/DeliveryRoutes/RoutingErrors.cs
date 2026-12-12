namespace OrderPro.Modules.Ordering.Domain.DeliveryRoutes;

public static class RoutingErrors
{
    public static readonly Error SlotIdentifiersRequired =
        Error.Problem("Routing.SlotIdentifiersRequired", "شناسه های بازه زمانی الزامی هستند.");

    public static readonly Error InvalidWindow =
        Error.Problem("Routing.InvalidWindow", "بازه زمانی تحویل نامعتبر است.");

    public static readonly Error InvalidDatePeriod =
        Error.Problem("Routing.InvalidDatePeriod", "بازه تاریخ نامعتبر است.");

    public static readonly Error RangeRequiresBounds =
        Error.Problem("Routing.RangeRequiresBounds", "بازه زمانی نیازمند تاریخ شروع و پایان است.");

    public static readonly Error InvalidDateRange =
        Error.Problem("Routing.InvalidDateRange", "تاریخ شروع نمی تواند بعد از تاریخ پایان باشد.");

    public static readonly Error InvalidCapacity =
        Error.Problem("Routing.InvalidCapacity", "ظرفیت باید بزرگتر از صفر باشد.");

    public static readonly Error SlotFull =
        Error.Problem("Routing.SlotFull", "ظرفیت بازه زمانی تحویل تکمیل شده است.");

    public static readonly Error SlotHasNoReservation =
        Error.Problem("Routing.SlotHasNoReservation", "بازه زمانی تحویل هیچ رزروی ندارد.");

    public static readonly Error CapacityBelowReserved =
        Error.Problem("Routing.CapacityBelowReserved", "ظرفیت جدید کمتر از تعداد سفارشات رزرو شده است.");

    public static readonly Error RouteIdentifiersRequired =
        Error.Problem("Routing.RouteIdentifiersRequired", "شناسه های مسیر الزامی هستند.");

    public static readonly Error InvalidRouteNumber =
        Error.Problem("Routing.InvalidRouteNumber", "شماره مسیر نامعتبر است.");

    public static readonly Error RouteNumberAlreadyExists =
        Error.Conflict("Routing.RouteNumberAlreadyExists", "شماره مسیر از قبل وجود دارد.");

    public static readonly Error TextTooLong =
        Error.Problem("Routing.TextTooLong", "متن وارد شده بسیار طولانی است.");

    public static readonly Error RouteNotPlanned =
        Error.Problem("Routing.RouteNotPlanned", "مسیر برنامه ریزی نشده است.");

    public static readonly Error RouteNotDispatched =
        Error.Problem("Routing.RouteNotDispatched", "مسیر ارسال نشده است.");

    public static readonly Error RouteHasPendingStops =
        Error.Problem("Routing.RouteHasPendingStops", "مسیر دارای توقف های در انتظار است.");

    public static readonly Error OnlyPlannedCanCancel =
        Error.Problem("Routing.OnlyPlannedCanCancel", "فقط مسیرهای برنامه ریزی شده قابل لغو هستند.");

    public static readonly Error InvalidStopIdentity =
        Error.Problem("Routing.InvalidStopIdentity", "شناسه توقف نامعتبر است.");

    public static readonly Error AddressRequired =
        Error.Problem("Routing.AddressRequired", "ثبت آدرس (Snapshot) الزامی است.");

    public static readonly Error StopNotPending =
        Error.Problem("Routing.StopNotPending", "توقف در وضعیت در انتظار نیست.");

    public static readonly Error RecipientAndProofRequired =
        Error.Problem("Routing.RecipientAndProofRequired", "اطلاعات گیرنده و مدرک تحویل الزامی است.");

    public static readonly Error InvalidCoordinates =
        Error.Problem("Routing.InvalidCoordinates", "مختصات جغرافیایی نامعتبر است.");

    public static readonly Error InvalidFailureReason =
        Error.Problem("Routing.InvalidFailureReason", "دلیل شکست نامعتبر است.");

    public static Error SlotNotFound(Guid id) =>
        Error.NotFound("Routing.SlotNotFound", $"بازه زمانی تحویل با شناسه {id} یافت نشد.");

    public static Error RouteNotFound(Guid id) =>
        Error.NotFound("Routing.RouteNotFound", $"مسیر با شناسه {id} یافت نشد.");

    public static Error StopNotFound(Guid id) =>
        Error.NotFound("Routing.StopNotFound", $"توقف مسیر با شناسه {id} یافت نشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Routing.ConcurrencyConflict", "مسیر از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error Conflict =
        Error.Conflict("Routing.Conflict", "ذخیره عملیات مسیریابی با خطا مواجه شد. لطفا دوباره تلاش کنید.");

    public static readonly Error InvalidStops =
        Error.Problem("Routing.InvalidStops", "توقف های مسیر نامعتبر هستند.");

    public static readonly Error InvalidSequences =
        Error.Problem("Routing.InvalidSequences", "ترتیب توقف های مسیر نامعتبر است.");

    public static readonly Error SequenceConflict =
        Error.Problem("Routing.SequenceConflict", "تداخل در ترتیب مسیر وجود دارد.");

    public static readonly Error OrderNotLoadable =
        Error.Problem("Routing.OrderNotLoadable", "امکان بارگیری این سفارش وجود ندارد.");

    public static readonly Error OrderBranchNotLoadable =
        Error.Problem("Routing.OrderBranchNotLoadable", "امکان بارگیری سفارش برای این شعبه وجود ندارد.");

    public static readonly Error AddressSnapshotMissing =
        Error.Problem("Routing.AddressSnapshotMissing", "اطلاعات آدرس تحویل ثبت نشده است.");

    public static readonly Error OrderAlreadyOnRoute =
        Error.Problem("Routing.OrderAlreadyOnRoute", "این سفارش از قبل در مسیر قرار دارد.");

    public static Error OrderAlreadyOnRouteNumber(string routeNumber) =>
        Error.Problem("Routing.OrderAlreadyOnRoute", $"سفارش از قبل در مسیر شماره {routeNumber} قرار دارد.");

    public static readonly Error RouteHasNoStops =
        Error.Problem("Routing.RouteHasNoStops", "مسیر هیچ توقفی ندارد.");

    public static readonly Error DispatchForbidden =
        Error.Failure("Routing.DispatchForbidden", "ارسال این مسیر مجاز نیست.");

    public static readonly Error InvalidAction =
        Error.Problem("Routing.InvalidAction", "عملیات مربوط به مسیر نامعتبر است.");

    public static readonly Error InvalidStopAction =
        Error.Problem("Routing.InvalidStopAction", "عملیات مربوط به توقف نامعتبر است.");

    public static readonly Error StopHasOutcome =
        Error.Problem("Routing.StopHasOutcome", "نتیجه این توقف قبلا ثبت شده است.");

    public static readonly Error TooManyStops =
        Error.Problem("Routing.TooManyStops", "تعداد توقف های مسیر بیش از حد مجاز است.");
}