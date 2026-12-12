namespace OrderPro.Modules.Ordering.Domain.DeliveryAssignments;

public static class DeliveryErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Delivery.IdentifiersRequired", "شناسه های تحویل الزامی هستند.");

    public static readonly Error InvalidTransition =
        Error.Problem("Delivery.InvalidTransition", "تغییر وضعیت تحویل نامعتبر است.");

    public static readonly Error ProofRequired =
        Error.Problem("Delivery.ProofRequired", "ارائه مدرک تحویل الزامی است.");

    public static readonly Error FailureReasonRequired =
        Error.Problem("Delivery.FailureReasonRequired", "ذکر دلیل شکست تحویل الزامی است.");

    public static Error NotFound(Guid assignmentId) =>
        Error.NotFound("Delivery.NotFound", $"تحویل با شناسه {assignmentId} یافت نشد.");

    public static readonly Error ClientOperationRequired =
        Error.Problem("Delivery.ClientOperationRequired", "شناسه عملیات کلاینت الزامی است.");

    public static readonly Error InvalidAction =
        Error.Problem("Delivery.InvalidAction", "عملیات تحویل نامعتبر است.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Delivery.ConcurrencyConflict", "تحویل از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error Conflict =
        Error.Conflict("Delivery.Conflict", "ذخیره تحویل با خطا مواجه شد. لطفا دوباره تلاش کنید.");
}
