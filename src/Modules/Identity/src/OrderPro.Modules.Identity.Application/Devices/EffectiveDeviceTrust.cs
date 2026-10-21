using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices;

internal static class EffectiveDeviceTrust
{
    internal const string MaxActiveKey = "DEVICE_MAX_ACTIVE";

    public static async Task<int> MaxActiveAsync(
        IRuntimeSettingReader reader,
        CancellationToken cancellationToken)
    {
        int configured = await reader.GetAsync(
            MaxActiveKey,
            DeviceTrustPolicy.DefaultMaxActiveDevices,
            cancellationToken);
        return DeviceTrustPolicy.NormalizeLimit(configured);
    }
}
