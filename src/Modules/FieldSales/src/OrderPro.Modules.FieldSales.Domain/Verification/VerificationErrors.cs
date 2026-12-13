using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Verification;

public static class VerificationErrors
{
    public static readonly Error InvalidDistance =
        Error.Problem("Verification.InvalidDistance", "فاصله GPS باید بین 10 تا 5000 متر باشد.");

    public static readonly Error InvalidText =
        Error.Problem("Verification.InvalidText", "متن وارد شده الزامی یا نامعتبر است.");

    public static readonly Error DefaultAlreadyExists =
        Error.Conflict("Verification.DefaultAlreadyExists", "یک سیاست اعتبارسنجی پیش فرض از قبل وجود دارد.");

    public static readonly Error NameAlreadyExists =
        Error.Conflict("Verification.NameAlreadyExists", "نام سیاست اعتبارسنجی از قبل وجود دارد.");

    public static Error NotFound(Guid policyId) =>
        Error.NotFound("Verification.NotFound", $"سیاست اعتبارسنجی با شناسه {policyId} یافت نشد.");

    public static readonly Error OverrideNotAllowed =
        Error.Conflict("Verification.OverrideNotAllowed", "اجازه لغو (Override) توسط سرپرست داده نشده است.");

    public static readonly Error OverrideForbidden =
        Error.Problem("Verification.OverrideForbidden", "کاربر سرپرست ویزیتور نیست و مجوز مدیریت ندارد.");

    public static readonly Error InvalidMode =
        Error.Problem("Verification.InvalidMode", "حالت اعتبارسنجی نامعتبر است.");
}
