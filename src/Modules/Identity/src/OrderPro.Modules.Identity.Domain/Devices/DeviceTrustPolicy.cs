namespace OrderPro.Modules.Identity.Domain.Devices;

public static class DeviceTrustPolicy
{
    public const int DefaultMaxActiveDevices = 2;
    public const int DefaultDeviceAccessIntervalHours = 0;

    public static int NormalizeLimit(int configured) => configured < 1 ? 1 : configured;

    public static int NormalizeIntervalHours(int configured) => configured < 0 ? 0 : configured;
}
