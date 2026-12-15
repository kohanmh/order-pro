
namespace OrderPro.Modules.Identity.Domain.Otps;

public static class OtpErrors
{
    public static readonly Error MobileInvalid =
        Error.Problem("Otp.MobileInvalid", "شماره موبایل ایرانی معتبر نیست");

    public static readonly Error BirthDateInvalid =
        Error.Problem("Registration.InvalidBirthDate", "تاریخ تولد معتبر نیست.");

    public static readonly Error CodeInvalid =
        Error.Problem("Otp.InvalidCode", "کد نامعتبر یا منقضی شده است");

    public static readonly Error IpRateLimited =
        Error.Problem("Otp.IpRateLimited", "درخواست بیش از حد از این آدرس");

    public static readonly Error MobileRateLimited =
        Error.Problem("Otp.MobileRateLimited", "لطفاً کمی صبر کنید و دوباره درخواست کنید");

    public static readonly Error DailyLimited =
        Error.Problem("Otp.DailyLimited", "تعداد درخواست روزانه شما به حداکثر رسیده است");

    public static readonly Error DailyIpLimited =
        Error.Problem("Otp.DailyIpLimited", "تعداد درخواست روزانه از این آدرس به حداکثر رسیده است");

    public static readonly Error VerifyRateLimited =
        Error.Problem("Otp.VerifyRateLimited", "تعداد تلاش\u200Cهای ناموفق بیش از حد مجاز است. لطفاً دوباره تلاش کنید");

    public static readonly Error SmsUnavailable =
        Error.Failure("Otp.SmsUnavailable", "سرویس پیامک موقتاً در دسترس نیست");

    public static readonly Error NotAllowed =
        Error.Problem("Otp.NotAllowed", "این شماره مجاز به ورود نیست. لطفاً با پشتیبانی تماس بگیرید.");

    public static readonly Error DeviceRequired =
        Error.Problem("Otp.DeviceRequired", "شناسه دستگاه الزامی است");

    public static readonly Error NotFound =
        Error.NotFound("Otp.NotFound", "The one-time password record was not found.");
}
