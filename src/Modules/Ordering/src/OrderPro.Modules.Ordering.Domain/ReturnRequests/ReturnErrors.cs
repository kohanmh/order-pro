namespace OrderPro.Modules.Ordering.Domain.ReturnRequests;

public static class ReturnErrors
{
    public static readonly Error InvalidRequest =
        Error.Problem("Returns.InvalidRequest", "درخواست مرجوعی نامعتبر است.");

    public static readonly Error LinesRequired =
        Error.Problem("Returns.LinesRequired", "ردیف های مرجوعی الزامی هستند.");

    public static readonly Error InvalidLine =
        Error.Problem("Returns.InvalidLine", "ردیف مرجوعی نامعتبر است.");

    public static readonly Error InvalidTransition =
        Error.Problem("Returns.InvalidTransition", "تغییر وضعیت مرجوعی نامعتبر است.");

    public static readonly Error NoFinancialLines =
        Error.Problem("Returns.NoFinancialLines", "مرجوعی هیچ ردیف مالی ندارد.");

    public static readonly Error InvalidQuantity =
        Error.Problem("Returns.InvalidQuantity", "تعداد باید بزرگتر از صفر باشد.");

    public static readonly Error TextTooLong =
        Error.Problem("Returns.TextTooLong", "متن وارد شده بسیار طولانی است.");

    public static readonly Error ReceiptExceedsRequested =
        Error.Problem("Returns.ReceiptExceedsRequested", "مقدار رسید مرجوعی از مقدار درخواست شده بیشتر است.");

    public static readonly Error InvalidReceiptText =
        Error.Problem("Returns.InvalidReceiptText", "متن مربوط به حمل و نقل نامعتبر است.");

    public static readonly Error AlreadyResolved =
        Error.Problem("Returns.AlreadyResolved", "مسئولیت مالی این مرجوعی قبلا تعیین تکلیف شده است.");

    public static readonly Error NegativePrice =
        Error.Problem("Returns.NegativePrice", "قیمت واحد نمی تواند منفی باشد.");

    public static Error NotFound(Guid returnId) =>
        Error.NotFound("Returns.NotFound", $"مرجوعی با شناسه {returnId} یافت نشد.");

    public static readonly Error ItemsImmutable =
        Error.Problem("Returns.ItemsImmutable", "اقلام مرجوعی غیرقابل تغییر هستند.");

    public static readonly Error NotApproved =
        Error.Problem("Returns.NotApproved", "مرجوعی تایید نشده است.");

    public static readonly Error ItemsRequired =
        Error.Problem("Returns.ItemsRequired", "اقلام مرجوعی الزامی هستند.");

    public static readonly Error ReceiptLinesRequired =
        Error.Problem("Returns.ReceiptLinesRequired", "ردیف های رسید مرجوعی الزامی هستند.");

    public static readonly Error LiabilityRouteMismatch =
        Error.Problem("Returns.LiabilityRouteMismatch", "مسئولیت مالی با راننده مسیر مطابقت ندارد.");

    public static Error LiabilityNotFound(Guid id) =>
        Error.NotFound("Returns.LiabilityNotFound", $"مسئولیت مالی با شناسه {id} یافت نشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Returns.ConcurrencyConflict", "مرجوعی از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error Conflict =
        Error.Conflict("Returns.Conflict", "ذخیره مرجوعی با خطا مواجه شد. لطفا دوباره تلاش کنید.");

    public static readonly Error RequiresDeliveredOrder =
        Error.Problem("Returns.RequiresDeliveredOrder", "مرجوعی نیازمند سفارش تحویل داده شده است.");

    public static readonly Error OrderLineMismatch =
        Error.Problem("Returns.OrderLineMismatch", "ردیف سفارش با مرجوعی مطابقت ندارد.");

    public static readonly Error QuantityExceedsRequest =
        Error.Problem("Returns.QuantityExceedsRequest", "تعداد مرجوعی از تعداد درخواست شده بیشتر است.");

    public static readonly Error SnapshotMismatch =
        Error.Problem("Returns.SnapshotMismatch", "اطلاعات ثبت شده (Snapshot) مطابقت ندارد.");

    public static readonly Error LineNotFound =
        Error.NotFound("Returns.LineNotFound", "ردیف سفارش یافت نشد.");

    public static Error ItemNotFound(Guid itemId) =>
        Error.NotFound("Returns.ItemNotFound", $"قلم مرجوعی با شناسه {itemId} یافت نشد.");

    public static readonly Error InvalidCondition =
        Error.Problem("Returns.InvalidCondition", "وضعیت یا نحوه رسیدگی به مرجوعی نامعتبر است.");

    public static readonly Error LiabilityPriceMismatch =
        Error.Problem("Returns.LiabilityPriceMismatch", "مسئولیت مالی باید از قیمت سفارش استفاده کند.");
}