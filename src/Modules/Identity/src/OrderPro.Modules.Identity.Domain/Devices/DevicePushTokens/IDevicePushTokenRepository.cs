namespace OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;

public interface IDevicePushTokenRepository
{
    Task<DevicePushToken?> GetByDeviceAndProviderAsync(
        Guid deviceId,
        PushProvider provider,
        CancellationToken cancellationToken = default);

    void Insert(DevicePushToken token);
}
