using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public static class NotificationErrors
{
    public static readonly Error RecipientsRequired =
        Error.Problem("Notification.RecipientsRequired", "حداقل یک گیرنده الزامی است.");

    public static readonly Error InvalidPayload =
        Error.Problem("Notification.InvalidPayload", "محتوای (Payload) اعلان نامعتبر است.");

    public static readonly Error IdentityUnavailable =
        Error.Problem("Notification.IdentityUnavailable", "اطلاعات تماس هویتی بارگذاری نشد.");

    public static readonly Error AccessTokenRequired =
        Error.Problem("Notification.AccessTokenRequired", "توکن دسترسی الزامی است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Notification.IdempotencyConflict", "کلید یکتای درخواست با محتوای متفاوتی استفاده مجدد شده است.");

    public static readonly Error DirectoryUnavailable =
        Error.Problem("Notification.DirectoryUnavailable", "دایرکتوری گیرندگان در دسترس نیست.");
}