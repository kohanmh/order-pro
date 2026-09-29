using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Devices;

public static class DeviceErrors
{
    public static readonly Error InvalidIdentity =
        Error.Problem("Devices.InvalidIdentity", "A user and a device identifier up to 255 characters are required.");

    public static readonly Error LegacyDeviceId =
        Error.Problem("Devices.LegacyDeviceId", "شناسه این دستگاه قدیمی است؛ کاربر باید دوباره وارد شود.");

    public static readonly Error LimitReached =
        Error.Problem("Devices.LimitReached", "ابتدا یکی از دستگاه های تاییدشده را غیرفعال کنید.");

    public static readonly Error NotFound =
        Error.NotFound("Devices.NotFound", "The device was not found.");
}
