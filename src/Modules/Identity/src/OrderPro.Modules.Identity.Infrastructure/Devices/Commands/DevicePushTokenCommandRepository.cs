using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DevicePushTokenCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<DevicePushToken, Guid, IdentityDbContext>(session), IDevicePushTokenCommandRepository
{
    public Task<DevicePushToken?> GetByDeviceAndProviderAsync(
        Guid deviceId,
        PushProvider provider,
        CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DevicePushToken>(
            token => token.DeviceId == deviceId && token.Provider == provider,
            cancellationToken);

}
