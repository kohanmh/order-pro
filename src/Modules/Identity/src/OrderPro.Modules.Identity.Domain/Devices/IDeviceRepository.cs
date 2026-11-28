using OrderPro.Modules.Identity.Domain;
namespace OrderPro.Modules.Identity.Domain.Devices;

public interface IDeviceRepository
{
    Task<Device?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Device?> GetByUserAndInstallationIdAsync(
        Guid userId,
        Guid installationId,
        AppClient appClient,
        CancellationToken cancellationToken = default);

    Task<bool> HasActiveInstallationForOtherUserAsync(
        Guid installationId,
        AppClient appClient,
        Guid excludeUserId,
        CancellationToken cancellationToken = default);

    Task<int> CountActiveAsync(
        Guid userId,
        AppClient appClient,
        Guid? excludeDeviceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Device>> ListByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Device>> ListByUserAsync(
        Guid userId,
        AppClient appClient,
        CancellationToken cancellationToken = default);

    void Insert(Device device);
}
