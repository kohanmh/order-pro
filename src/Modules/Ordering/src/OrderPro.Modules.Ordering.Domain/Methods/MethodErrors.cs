using System.Text.RegularExpressions;

namespace OrderPro.Modules.Ordering.Domain.Methods;

public static class MethodErrors
{
    public static Error NotFound(Guid methodId) =>
        Error.NotFound("OrderMethods.NotFound", $"روش با شناسه {methodId} یافت نشد.");

    public static readonly Error IdentifiersRequired =
        Error.Problem("OrderMethods.IdentifiersRequired", "شناسه های روش الزامی هستند.");

    public static readonly Error InvalidCode =
        Error.Problem("OrderMethods.InvalidCode", "کد روش نامعتبر است.");

    public static readonly Error InvalidConfiguration =
        Error.Problem("OrderMethods.InvalidConfiguration", "پیکربندی روش نامعتبر است.");

    public static readonly Error DefaultMustBeActive =
        Error.Problem("OrderMethods.DefaultMustBeActive", "روش پیش فرض باید فعال باشد.");

    public static readonly Error DefaultCannotArchive =
        Error.Problem("OrderMethods.DefaultCannotArchive", "روش پیش فرض قابل آرشیو کردن نیست.");

    public static readonly Error FundingConflict =
        Error.Problem("OrderMethods.FundingConflict", "تداخل در منبع تامین مالی روش پرداخت وجود دارد.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("OrderMethods.CodeAlreadyExists", "کد روش از قبل وجود دارد.");

    public static readonly Error KindInvalid =
        Error.Problem("OrderMethods.KindInvalid", "نوع روش نامعتبر است.");

    public static readonly Error InvalidCursor =
        Error.Problem("OrderMethods.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("OrderMethods.ConcurrencyConflict", "روش از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error Conflict =
        Error.Conflict("OrderMethods.Conflict", "ذخیره روش با خطا مواجه شد. لطفا دوباره تلاش کنید.");

    public static readonly Error CodeImmutable =
        Error.Problem("OrderMethods.CodeImmutable", "کد روش غیرقابل تغییر است.");
}

internal static partial class MethodRules
{
    public static Result ValidateCode(string code)
    {
        if (!CodePattern().IsMatch(code) || code.Length > 100)
        {
            return Result.Failure(MethodErrors.InvalidCode);
        }

        return Result.Success();
    }

    public static Result ValidateConfiguration(string name, int sortOrder, bool isDefault, bool isActive)
    {
        if (name.Length is 0 or > 150 || sortOrder < 0)
        {
            return Result.Failure(MethodErrors.InvalidConfiguration);
        }

        if (isDefault && !isActive)
        {
            return Result.Failure(MethodErrors.DefaultMustBeActive);
        }

        return Result.Success();
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
