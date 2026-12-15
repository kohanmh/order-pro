using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public static class PostalCodeInquiryErrors
{
    public static readonly Error Misconfigured = Error.Failure(
        "PostalInquiry.Misconfigured",
        "سرویس استعلام کدپستی پیکربندی نشده است. لطفاً با پشتیبانی تماس بگیرید.");

    public static readonly Error ProviderDisabled = Error.Problem(
        "PostalInquiry.ProviderDisabled",
        "استعلام کدپستی فعلاً غیرفعال است.");

    public static readonly Error UnsupportedProvider = Error.Problem(
        "PostalInquiry.UnsupportedProvider",
        "ارائه\u200Cدهنده استعلام کدپستی پشتیبانی نمی\u200Cشود.");

    public static readonly Error ProviderError = Error.Failure(
        "PostalInquiry.ProviderError",
        "سرویس استعلام کدپستی پاسخ ناموفق برگرداند. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error InvalidResponse = Error.Failure(
        "PostalInquiry.InvalidResponse",
        "پاسخ سرویس استعلام کدپستی قابل پردازش نیست. لطفاً بعداً دوباره تلاش کنید.");

    public static readonly Error NotFound = Error.NotFound(
        "PostalInquiry.NotFound",
        "اطلاعاتی برای این کدپستی یافت نشد.");

    public static readonly Error Timeout = Error.Failure(
        "PostalInquiry.Timeout",
        "زمان انتظار برای استعلام کدپستی به پایان رسید. لطفاً دوباره تلاش کنید.");

    public static readonly Error Unavailable = Error.Failure(
        "PostalInquiry.Unavailable",
        "سرویس استعلام کدپستی در دسترس نیست.");
}
