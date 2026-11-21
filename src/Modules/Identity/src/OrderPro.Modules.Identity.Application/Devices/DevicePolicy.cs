using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Devices;

internal static class DevicePolicy
{
    public static int MaxActive(User? user) =>
        DeviceTrustPolicy.NormalizeLimit(
            user?.MaxActiveDevices ?? DeviceTrustPolicy.DefaultMaxActiveDevices);

    public static int AccessIntervalHours(User? user) =>
        DeviceTrustPolicy.NormalizeIntervalHours(
            user?.DeviceAccessIntervalHours ?? DeviceTrustPolicy.DefaultDeviceAccessIntervalHours);
}
