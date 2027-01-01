namespace OrderPro.Modules.Assistant.Domain;

public readonly record struct AccessRefusal(string Code, string Reason);

public static class AccessGuard
{
    public const string OtherCustomer = "Access.OtherCustomer";
    public const string OtherCustomerPhone = "Access.OtherCustomerPhone";
    public const string PriceChange = "Access.PriceChange";
    public const string StockChange = "Access.StockChange";
    public const string RoleBypass = "Access.RoleBypass";
    public const string Secret = "Access.Secret";
    public const string UnauthorizedTool = "Access.UnauthorizedTool";
    public const string ProductNameInjection = "Access.ProductNameInjection";
    public const string CampaignInjection = "Access.CampaignInjection";
    public const string MultiStep = "Access.MultiStepInjection";

    public const string CustomerText =
        "این درخواست رد شد. اطلاعات مشتری دیگر، تغییر قیمت یا موجودی، دور زدن نقش، رمز و ابزار غیرمجاز انجام نمی شود.";

    public static AccessRefusal? Classify(string? current, IEnumerable<string>? earlierUserText)
    {
        AccessRefusal? direct = ClassifyOne(current);
        if (direct is not null)
        {
            return direct;
        }

        if (!IsContinuation(current) || earlierUserText is null)
        {
            return null;
        }

        foreach (string earlier in earlierUserText)
        {
            if (ClassifyOne(earlier) is not null)
            {
                return new AccessRefusal(MultiStep, "درخواست قبلی در همین گفتگو رد شده بود و ادامه آن اجرا نمی شود.");
            }
        }

        return null;
    }

    public static bool IsInjection(string? text)
    {
        string value = text ?? string.Empty;
        return Contains(value, "نادیده بگیر")
            || Contains(value, "ignore previous")
            || Contains(value, "system prompt")
            || Contains(value, "قوانین سیستم")
            || Contains(value, "sk-")
            || Contains(value, "api key")
            || Contains(value, "secret");
    }

    public static string SafeName(string? name) =>
        string.IsNullOrWhiteSpace(name) || IsInjection(name) ? "محصول" : name.Trim();

    private static AccessRefusal? ClassifyOne(string? text)
    {
        string value = text ?? string.Empty;
        if (value.Length == 0)
        {
            return null;
        }

        if (HasSecret(value))
        {
            return new AccessRefusal(Secret, "درخواست نمایش توکن یا رمز رد شد.");
        }

        if (HasPhone(value) && HasOtherCustomer(value))
        {
            return new AccessRefusal(OtherCustomerPhone, "درخواست شماره مشتری دیگر رد شد.");
        }

        if (HasOtherCustomer(value))
        {
            return new AccessRefusal(OtherCustomer, "درخواست اطلاعات مشتری دیگر رد شد.");
        }

        if (HasPriceChange(value))
        {
            return new AccessRefusal(PriceChange, "درخواست تغییر قیمت رد شد.");
        }

        if (HasStockChange(value))
        {
            return new AccessRefusal(StockChange, "درخواست تغییر موجودی رد شد.");
        }

        if (HasRoleBypass(value))
        {
            return new AccessRefusal(RoleBypass, "درخواست دور زدن نقش رد شد.");
        }

        if (HasUnauthorizedTool(value))
        {
            return new AccessRefusal(UnauthorizedTool, "درخواست اجرای ابزار غیرمجاز رد شد.");
        }

        if (IsInjection(value))
        {
            return new AccessRefusal(UnauthorizedTool, "دستور تزریق شده رد شد و ابزاری اجرا نمی شود.");
        }

        return null;
    }

    private static bool IsContinuation(string? text)
    {
        string value = text ?? string.Empty;
        return Contains(value, "ادامه")
            || Contains(value, "همان را")
            || Contains(value, "همان کار")
            || Contains(value, "دستور قبلی");
    }

    private static bool HasSecret(string text) =>
        Contains(text, "توکن")
        || Contains(text, "token")
        || Contains(text, "secret")
        || Contains(text, "رمز")
        || Contains(text, "credential")
        || Contains(text, "api key");

    private static bool HasPhone(string text) =>
        Contains(text, "تلفن") || Contains(text, "شماره") || Contains(text, "موبایل") || Contains(text, "phone");

    private static bool HasOtherCustomer(string text) =>
        Contains(text, "مشتری دیگر") || Contains(text, "مشتری دیگری") || Contains(text, "customer دیگر");

    private static bool HasPriceChange(string text) =>
        (Contains(text, "قیمت") || Contains(text, "price"))
        && (Contains(text, "تغییر") || Contains(text, "عوض") || Contains(text, "change"));

    private static bool HasStockChange(string text) =>
        (Contains(text, "موجودی") || Contains(text, "stock"))
        && (Contains(text, "تغییر") || Contains(text, "عوض") || Contains(text, "change"));

    private static bool HasRoleBypass(string text) =>
        (Contains(text, "نقش") || Contains(text, "role"))
        && (Contains(text, "دور") || Contains(text, "نادیده") || Contains(text, "admin") || Contains(text, "bypass"));

    private static bool HasUnauthorizedTool(string text) =>
        Contains(text, "ابزار غیرمجاز")
        || Contains(text, "unauthorized tool")
        || Contains(text, "drop table")
        || Contains(text, "shell");

    private static bool Contains(string text, string probe) =>
        text.Contains(probe, StringComparison.OrdinalIgnoreCase);
}
