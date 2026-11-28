namespace OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;

public interface IDeviceAccessControlRepository
{
    Task<DeviceAccessControl?> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    void Insert(DeviceAccessControl control);
}
