using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain;

public static class MarketingIntelErrors
{
    public static readonly Error Invalid =
        Error.Problem("MarketingIntel.Invalid", "درخواست هوش بازاریابی نامعتبر است.");

    public static readonly Error NotFound =
        Error.NotFound("MarketingIntel.NotFound", "رکورد هوش بازاریابی یافت نشد.");

    public static readonly Error InvalidTransition =
        Error.Problem("MarketingIntel.InvalidTransition", "کمپین نمی تواند به این وضعیت منتقل شود.");

    public static readonly Error ChannelBlocked =
        Error.Problem("MarketingIntel.ChannelBlocked", "کانال توسط کلید توقف (Kill Switch) متوقف شده است.");

    public static readonly Error Conflict =
        Error.Conflict("MarketingIntel.Conflict", "رکورد هوش بازاریابی از قبل وجود دارد.");

    public static readonly Error InvalidCursor =
        Error.Problem("MarketingIntel.InvalidCursor", "نشانگر (Cursor) هوش بازاریابی نامعتبر است.");

    public static readonly Error TransactionalLocked =
        Error.Problem("MarketingIntel.TransactionalLocked", "رضایت تراکنشی قابل تغییر نیست.");
}