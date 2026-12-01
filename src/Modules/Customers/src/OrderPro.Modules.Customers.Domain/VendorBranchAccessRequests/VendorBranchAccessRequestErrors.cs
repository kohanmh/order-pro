namespace OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

public static class VendorBranchAccessRequestErrors
{
    public static readonly Error VendorAlreadyActive =
        Error.Conflict("VendorBranchAccessRequests.VendorAlreadyActive", "این شرکت پخش برای فروشگاه فعال است.");

    public static Error NotFound(Guid requestId) =>
        Error.NotFound("VendorBranchAccessRequests.NotFound", $"درخواست دسترسی با شناسه {requestId} یافت نشد.");

    public static readonly Error IdentifiersRequired =
        Error.Problem("VendorBranchAccessRequests.IdentifiersRequired", "شناسه\u200Cهای کاربر، مشتری، فروشگاه و شرکت پخش الزامی هستند.");

    public static readonly Error InvalidStatus =
        Error.Problem("VendorBranchAccessRequests.InvalidStatus", "وضعیت درخواست نامعتبر است.");

    public static readonly Error RequestAlreadyReviewed =
        Error.Conflict("VendorBranchAccessRequests.RequestAlreadyReviewed", "این درخواست قبلا بررسی شده است و قابل تغییر نیست.");

    public static readonly Error PendingRequestAlreadyExists =
        Error.Conflict("VendorBranchAccessRequests.PendingRequestAlreadyExists", "یک درخواست در انتظار بررسی برای این شرکت پخش و فروشگاه وجود دارد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorBranchAccessRequests.ConcurrencyConflict", "درخواست از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("VendorBranchAccessRequests.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error ReviewNoteTooLong =
        Error.Problem("VendorBranchAccessRequests.ReviewNoteTooLong", "متن یادداشت بررسی نمی تواند بیش از ۵۰۰ کاراکتر باشد.");

    public static readonly Error CannotCancel =
        Error.Problem("VendorBranchAccessRequests.CannotCancel", "امکان لغو این درخواست وجود ندارد.");
}
