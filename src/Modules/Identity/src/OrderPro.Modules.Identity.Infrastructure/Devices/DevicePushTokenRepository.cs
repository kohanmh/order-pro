using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DevicePushTokenRepository(IdentityDbContext context) : IDevicePushTokenRepository
{
    public Task<DevicePushToken?> GetByDeviceAndProviderAsync(
        Guid deviceId,
        PushProvider provider,
        CancellationToken cancellationToken = default) =>
        context.DevicePushTokens.FirstOrDefaultAsync(
            token => token.DeviceId == deviceId && token.Provider == provider,
            cancellationToken);

    public void Insert(DevicePushToken token) => context.DevicePushTokens.Add(token);
}
