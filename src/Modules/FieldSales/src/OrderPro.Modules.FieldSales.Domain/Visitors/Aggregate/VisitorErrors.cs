using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Visitors;

public static class VisitorErrors
{
    public static readonly Error InvalidIdentity =
        Error.Problem("Visitors.InvalidIdentity", "شناسه ویزیتور نامعتبر است.");

    public static readonly Error InvalidText =
        Error.Problem("Visitors.InvalidText", "متن الزامی نامعتبر است.");

    public static readonly Error UserAlreadyExists =
        Error.Conflict("Visitors.UserAlreadyExists", "ویزیتور برای این کاربر از قبل وجود دارد.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Visitors.CodeAlreadyExists", "کد ویزیتور از قبل وجود دارد.");

    public static Error NotFound(Guid visitorId) =>
        Error.NotFound("Visitors.NotFound", $"ویزیتور با شناسه {visitorId} یافت نشد.");

    public static readonly Error NotActive =
        Error.NotFound("Visitors.NotActive", "پروفایل ویزیتور فعال یافت نشد.");

    public static readonly Error InvalidLocation =
        Error.Problem("Visitors.InvalidLocation", "داده های موقعیت مکانی ویزیتور نامعتبر است.");

    public static readonly Error InvalidLocationHistoryRange =
        Error.Problem(
            "Visitors.InvalidLocationHistoryRange",
            "بازه تاریخچه موقعیت مکانی باید معتبر باشد و نمی تواند بیش از ۳۱ روز باشد.");

    public static readonly Error NotificationUnavailable =
        Error.Problem("Visitors.NotificationUnavailable", "سرویس اعلان ویزیتور در دسترس نیست.");
}
