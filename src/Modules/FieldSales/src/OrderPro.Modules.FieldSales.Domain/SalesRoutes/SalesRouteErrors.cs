using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public static class SalesRouteErrors
{
    public static Error NotFound(Guid routeId) =>
        Error.NotFound("SalesRoutes.NotFound", $"مسیر فروش با شناسه {routeId} یافت نشد.");

    public static readonly Error InvalidText =
        Error.Problem("SalesRoutes.InvalidText", "متن الزامی نامعتبر است.");

    public static readonly Error InvalidPolicy =
        Error.Problem("SalesRoutes.InvalidPolicy", "سیاست تایید نامعتبر است.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("SalesRoutes.CodeAlreadyExists", "کد مسیر فروش از قبل وجود دارد.");

    public static readonly Error IdentifiersRequired =
        Error.Problem("RouteVisits.IdentifiersRequired", "شناسه های بازدید الزامی هستند.");

    public static readonly Error ClosedVisit =
        Error.Problem("RouteVisits.ClosedVisit", "بازدید بسته شده است.");

    public static readonly Error VisitInProgressCannotDelete =
        Error.Problem("RouteVisits.InProgressCannotDelete", "بازدید در حال انجام قابل حذف نیست.");

    public static readonly Error AlreadyCompleted =
        Error.Problem("RouteVisits.AlreadyCompleted", "بازدید قبلا تکمیل شده است.");

    public static readonly Error InvalidOutcome =
        Error.Problem("RouteVisits.InvalidOutcome", "نتیجه بازدید نامعتبر است.");

    public static readonly Error InvalidVisitActivity =
        Error.Problem("RouteVisits.InvalidActivity", "فعالیت بازدید نامعتبر است.");

    public static readonly Error OrderRequired =
        Error.Problem("RouteVisits.OrderRequired", "زمانی که نتیجه بازدید سفارش است، ثبت سفارش الزامی است.");

    public static readonly Error OrderMismatch =
        Error.Problem("RouteVisits.OrderMismatch", "سفارش ثبت شده با این بازدید مطابقت ندارد.");

    public static readonly Error SupervisorRequired =
        Error.Problem("RouteVisits.SupervisorRequired", "شناسه سرپرست الزامی است.");

    public static readonly Error OnlyUnverifiedCanOverride =
        Error.Problem("RouteVisits.OnlyUnverifiedCanOverride", "فقط بازدیدهای تایید نشده قابل نادیده گرفتن هستند.");

    public static readonly Error InvalidOverrideReason =
        Error.Problem("RouteVisits.InvalidOverrideReason", "دلیل نادیده گرفتن نامعتبر است.");

    public static readonly Error RouteAndStoreRequired =
        Error.Problem("RouteStores.RouteAndStoreRequired", "مسیر و فروشگاه الزامی هستند.");

    public static readonly Error InvalidSequence =
        Error.Problem("RouteStores.InvalidSequence", "ترتیب (Sequence) نمی تواند منفی باشد.");

    public static readonly Error CustomerRequired =
        Error.Problem("RouteStores.CustomerRequired", "شناسه مشتری الزامی است.");

    public static readonly Error InvalidCoordinates =
        Error.Problem("RouteStores.InvalidCoordinates", "مختصات جغرافیایی نامعتبر است.");

    public static readonly Error VerificationReferenceTooLong =
        Error.Problem("RouteStores.VerificationReferenceTooLong", "مرجع تایید فروشگاه بسیار طولانی است.");

    public static readonly Error InvalidCadence =
        Error.Problem("RouteSchedules.InvalidCadence", "بازه زمانی (Cadence) مسیر نامعتبر است.");

    public static readonly Error RouteOrVisitorRequired =
        Error.Problem("ScheduleExceptions.RouteOrVisitorRequired", "مسیر یا ویزیتور الزامی است.");

    public static readonly Error ReasonTooLong =
        Error.Problem("ScheduleExceptions.ReasonTooLong", "متن دلیل بسیار طولانی است.");

    public static Error VisitNotFound(Guid visitId) =>
        Error.NotFound("RouteVisits.NotFound", $"بازدید با شناسه {visitId} یافت نشد.");

    public static Error RouteStoreNotFound(Guid id) =>
        Error.NotFound("RouteStores.NotFound", $"فروشگاه مسیر با شناسه {id} یافت نشد.");

    public static Error ScheduleNotFound(Guid id) =>
        Error.NotFound("RouteSchedules.NotFound", $"برنامه زمانی مسیر با شناسه {id} یافت نشد.");

    public static Error ExceptionNotFound(Guid id) =>
        Error.NotFound("ScheduleExceptions.NotFound", $"استثنای برنامه زمانی با شناسه {id} یافت نشد.");

    public static readonly Error TrustedStoreMissing =
        Error.Problem("RouteVisits.TrustedStoreMissing", "اطلاعات پایه فروشگاه مورد اعتماد یافت نشد.");

    public static readonly Error InvalidAction =
        Error.Problem("ScheduleExceptions.InvalidAction", "عملیات استثنای برنامه زمانی نامعتبر است.");

    public static readonly Error StoreNotOnRoute =
        Error.Problem("RouteVisits.StoreNotOnRoute", "فروشگاه یک ایستگاه فعال در این مسیر نیست.");

    public static readonly Error CustomerMismatch =
        Error.Problem("RouteVisits.CustomerMismatch", "مشتری با ایستگاه فروشگاه در مسیر مطابقت ندارد.");

    public static readonly Error ScheduleExceptionSkip =
        Error.Problem("RouteVisits.ScheduleExceptionSkip", "استثنای برنامه زمانی بازدیدهای این روز را نادیده می گیرد.");

    public static readonly Error VisitorNotScheduled =
        Error.Problem("RouteVisits.VisitorNotScheduled", "ویزیتور برای این مسیر در تاریخ بازدید برنامه ریزی نشده است.");
}
