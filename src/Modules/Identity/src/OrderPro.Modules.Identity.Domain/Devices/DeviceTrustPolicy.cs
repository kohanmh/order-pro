namespace OrderPro.Modules.Identity.Domain.Devices;

public static class DeviceTrustPolicy
{
    public const int DefaultMaxActiveDevices = 2;

    public static int NormalizeLimit(int configured) => configured < 1 ? 1 : configured;
}
