namespace OrderPro.Modules.Identity.Domain.Devices;

public interface IDeviceRepository
{
    Task<Device?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Device?> GetByUserAndDeviceIdAsync(Guid userId, string deviceId, CancellationToken cancellationToken = default);
    Task<int> CountApprovedActiveAsync(Guid userId, Guid? excludeDeviceId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Device>> ListByUserAsync(Guid userId, CancellationToken cancellationToken = default);
    void Insert(Device device);
}
