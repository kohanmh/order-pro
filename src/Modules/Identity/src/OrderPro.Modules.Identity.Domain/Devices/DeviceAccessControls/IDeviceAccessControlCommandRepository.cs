using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;

public interface IDeviceAccessControlCommandRepository : IGenericCommandRepository<DeviceAccessControl, Guid>
{

}
