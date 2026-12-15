using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public static class IdentityInquiryErrors
{
    public static readonly Error Misconfigured = Error.Failure(
        "IdentityInquiry.Misconfigured",
        "سرویس استعلام هویت پیکربندی نشده است. لطفاً با پشتیبانی تماس بگیرید.");

    public static readonly Error ProviderDisabled = Error.Problem(
        "IdentityInquiry.ProviderDisabled",
        "استعلام اطلاعات هویتی فعلاً غیرفعال است.");

    public static readonly Error UnsupportedProvider = Error.Problem(
        "IdentityInquiry.UnsupportedProvider",
        "ارائه\u200Cدهنده استعلام هویت پشتیبانی نمی\u200Cشود.");

    public static readonly Error AuthenticationFailed = Error.Failure(
        "IdentityInquiry.AuthenticationFailed",
        "احراز هویت سرویس استعلام هویت ناموفق بود. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error ProviderError = Error.Failure(
        "IdentityInquiry.ProviderError",
        "سرویس استعلام هویت پاسخ ناموفق برگرداند. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error InvalidResponse = Error.Failure(
        "IdentityInquiry.InvalidResponse",
        "پاسخ سرویس استعلام هویت قابل پردازش نیست. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error NotFound = Error.NotFound(
        "IdentityInquiry.NotFound",
        "اطلاعات هویتی برای این مشخصات یافت نشد.");

    public static readonly Error Timeout = Error.Failure(
        "IdentityInquiry.Timeout",
        "زمان انتظار برای استعلام هویت به پایان رسید. لطفاً دوباره تلاش کنید.");

    public static readonly Error Unavailable = Error.Failure(
        "IdentityInquiry.Unavailable",
        "سرویس استعلام هویت در دسترس نیست.");
}
