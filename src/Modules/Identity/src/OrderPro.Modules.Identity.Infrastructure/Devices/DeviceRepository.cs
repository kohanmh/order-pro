using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceRepository(IdentityDbContext context) : IDeviceRepository
{
    public Task<Device?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Devices.FirstOrDefaultAsync(device => device.Id == id, cancellationToken);

    public async Task<Device?> GetByUserAndDeviceIdAsync(
        Guid userId,
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        string key = Device.NormalizeClientDeviceId(deviceId);
        if (key.Length == 0)
        {
            return null;
        }

        Device? exact = await context.Devices.FirstOrDefaultAsync(
            device => device.UserId == userId && device.DeviceId == key,
            cancellationToken);
        if (exact is not null || !Guid.TryParse(key, out Guid parsed) || parsed == Guid.Empty)
        {
            return exact;
        }

        // Legacy rows may store N / B / P forms of the same installation Guid.
        string compact = parsed.ToString("N");
        string braces = parsed.ToString("B");
        string parens = parsed.ToString("P");
        return await context.Devices.FirstOrDefaultAsync(
            device => device.UserId == userId
                && (device.DeviceId == compact
                    || device.DeviceId == braces
                    || device.DeviceId == parens),
            cancellationToken);
    }

    public Task<int> CountApprovedActiveAsync(Guid userId, Guid? excludeDeviceId, CancellationToken cancellationToken = default) =>
        context.Devices.CountAsync(
            device => device.UserId == userId
                && device.IsActive
                && device.IsApproved
                && (excludeDeviceId == null || device.Id != excludeDeviceId),
            cancellationToken);

    public async Task<IReadOnlyList<Device>> ListByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.Devices
            .Where(device => device.UserId == userId)
            .OrderByDescending(device => device.IsActive)
            .ThenBy(device => device.IsApproved)
            .ThenByDescending(device => device.LastSeen)
            .ToListAsync(cancellationToken);

    public void Insert(Device device) => context.Devices.Add(device);
}
