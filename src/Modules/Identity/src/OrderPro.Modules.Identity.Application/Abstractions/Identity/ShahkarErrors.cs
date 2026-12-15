using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public static class ShahkarErrors
{
    public static readonly Error Misconfigured = Error.Failure(
        "Shahkar.Misconfigured",
        "سرویس استعلام هویت پیکربندی نشده است. لطفاً با پشتیبانی تماس بگیرید.");

    public static readonly Error UnsupportedProvider = Error.Problem(
        "Shahkar.UnsupportedProvider",
        "ارائه\u200Cدهنده استعلام شاهکار پشتیبانی نمی\u200Cشود.");

    public static readonly Error AuthenticationFailed = Error.Failure(
        "Shahkar.AuthenticationFailed",
        "احراز هویت سرویس استعلام ناموفق بود. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error AccessDenied = Error.Failure(
        "Shahkar.AccessDenied",
        "دسترسی به سرویس استعلام رد شد. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error ProviderError = Error.Failure(
        "Shahkar.ProviderError",
        "سرویس استعلام پاسخ ناموفق برگرداند. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error InvalidResponse = Error.Failure(
        "Shahkar.InvalidResponse",
        "پاسخ سرویس استعلام قابل پردازش نیست. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error VerificationFailed = Error.Problem(
        "Shahkar.VerificationFailed",
        "استعلام شاهکار ناموفق بود. لطفاً اطلاعات را بررسی کنید یا بعداً تلاش کنید.");

    public static readonly Error Timeout = Error.Failure(
        "Shahkar.Timeout",
        "زمان انتظار برای استعلام شاهکار به پایان رسید. لطفاً دوباره تلاش کنید.");

    public static readonly Error Unavailable = Error.Failure(
        "Shahkar.Unavailable",
        "سرویس استعلام شاهکار در دسترس نیست.");
}
