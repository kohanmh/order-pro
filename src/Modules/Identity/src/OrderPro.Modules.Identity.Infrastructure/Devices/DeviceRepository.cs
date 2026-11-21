using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceRepository(IdentityDbContext context) : IDeviceRepository
{
    public Task<Device?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Devices.FirstOrDefaultAsync(device => device.Id == id, cancellationToken);

    public Task<Device?> GetByUserAndInstallationIdAsync(
        Guid userId,
        Guid installationId,
        AppClient appClient,
        CancellationToken cancellationToken = default) =>
        context.Devices.FirstOrDefaultAsync(
            device => device.UserId == userId
                && device.InstallationId == installationId
                && device.AppClient == appClient,
            cancellationToken);

    public Task<int> CountActiveAsync(
        Guid userId,
        AppClient appClient,
        Guid? excludeDeviceId,
        CancellationToken cancellationToken = default) =>
        context.Devices.CountAsync(
            device => device.UserId == userId
                && device.AppClient == appClient
                && device.IsActive
                && (excludeDeviceId == null || device.Id != excludeDeviceId),
            cancellationToken);

    public async Task<IReadOnlyList<Device>> ListByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.Devices
            .Where(device => device.UserId == userId)
            .OrderByDescending(device => device.IsActive)
            .ThenByDescending(device => device.LastSeenAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Device>> ListByUserAsync(
        Guid userId,
        AppClient appClient,
        CancellationToken cancellationToken = default) =>
        await context.Devices
            .Where(device => device.UserId == userId && device.AppClient == appClient)
            .OrderByDescending(device => device.IsActive)
            .ThenByDescending(device => device.LastSeenAt)
            .ToListAsync(cancellationToken);

    public void Insert(Device device) => context.Devices.Add(device);
}
