namespace OrderPro.Modules.Identity.Domain.Devices;

public static class DeviceErrors
{
    public static readonly Error InvalidIdentity =
        Error.Problem("Devices.InvalidIdentity", "شناسه کاربر و یک پلتفرم دستگاه معتبر الزامی است.");

    public static readonly Error LimitReached =
        Error.Problem("Devices.LimitReached", "ابتدا یکی از دستگاه های فعال را غیرفعال کنید.");

    public static readonly Error NotFound =
        Error.NotFound("Devices.NotFound", "دستگاه یافت نشد.");

    public static readonly Error NotValid =
        Error.Conflict("Devices.NotValid", "این دستگاه برای ورود معتبر نیست.");

    public static readonly Error SwitchNotAllowedYet =
        Error.Problem("Devices.SwitchNotAllowedYet", "تغییر دستگاه تا پایان بازه زمانی محدودیت امکان پذیر نیست.");

    public static readonly Error InstallationInUse =
        Error.Conflict("Devices.InstallationInUse", "این دستگاه قبلاً برای کاربر دیگری فعال شده است.");

    public static readonly Error InvalidPushToken =
        Error.Problem("Devices.InvalidPushToken", "توکن پوش (Push Token) نامعتبر است.");
}
