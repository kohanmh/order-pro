namespace OrderPro.Modules.Identity.Domain.Devices;

public interface IDeviceAccessControlRepository
{
    Task<DeviceAccessControl?> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    void Insert(DeviceAccessControl control);
}
