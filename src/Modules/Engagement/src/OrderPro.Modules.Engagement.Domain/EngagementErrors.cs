namespace OrderPro.Modules.Engagement.Domain;

public static class EngagementErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Engagement.IdempotencyKeyRequired", "کلید یکتای درخواست (Idempotency Key) الزامی است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Engagement.IdempotencyConflict", "کلید یکتای درخواست متعلق به عملیات دیگری است.");

    public static readonly Error AccessTokenRequired =
        Error.Problem("Engagement.AccessTokenRequired", "برای فراخوانی سرویس مشتریان، توکن دسترسی الزامی است.");

    public static readonly Error CustomersUnavailable =
        Error.Problem("Engagement.CustomersUnavailable", "امکان ارتباط با سرویس مشتریان وجود ندارد.");

    public static readonly Error NotificationUnavailable =
        Error.Problem("Engagement.NotificationUnavailable", "امکان ارتباط با سرویس اعلان وجود ندارد.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Engagement.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");
}
