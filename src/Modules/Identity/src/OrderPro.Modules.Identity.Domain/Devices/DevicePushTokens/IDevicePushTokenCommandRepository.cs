using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;

public interface IDevicePushTokenCommandRepository : IGenericCommandRepository<DevicePushToken, Guid>
{
    Task<DevicePushToken?> GetByDeviceAndProviderAsync(
        Guid deviceId,
        PushProvider provider,
        CancellationToken cancellationToken = default);

}
