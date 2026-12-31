using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<Device, Guid, IdentityDbContext>(session), IDeviceCommandRepository
{
    public override Task<Device?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<Device>(device => device.Id == id, cancellationToken);

    public Task<Device?> GetByUserAndInstallationIdAsync(
        Guid userId,
        Guid installationId,
        AppClient appClient,
        CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<Device>(
            device => device.UserId == userId
                && device.InstallationId == installationId
                && device.AppClient == appClient,
            cancellationToken);

    public Task<bool> HasActiveInstallationForOtherUserAsync(
        Guid installationId,
        AppClient appClient,
        Guid excludeUserId,
        CancellationToken cancellationToken = default) =>
        ExistsAsync(
            device => device.InstallationId == installationId
                && device.AppClient == appClient
                && device.IsActive
                && device.UserId != excludeUserId,
            cancellationToken);

    public Task<int> CountActiveAsync(
        Guid userId,
        AppClient appClient,
        Guid? excludeDeviceId,
        CancellationToken cancellationToken = default) =>
        CountAsync(
            device => device.UserId == userId
                && device.AppClient == appClient
                && device.IsActive
                && (excludeDeviceId == null || device.Id != excludeDeviceId),
            cancellationToken);

    public async Task<IReadOnlyList<Device>> ListByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await LoadDescendingWhereAsync(device => device.UserId == userId, device => device.IsActive, device => device.LastSeenAt, cancellationToken);

    public async Task<IReadOnlyList<Device>> ListByUserAsync(
        Guid userId,
        AppClient appClient,
        CancellationToken cancellationToken = default) =>
        await LoadDescendingWhereAsync(device => device.UserId == userId && device.AppClient == appClient, device => device.IsActive, device => device.LastSeenAt, cancellationToken);

}
