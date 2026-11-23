namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

public sealed record GetAdminDeviceQuery(Guid Id) : IQuery<DeviceAdminResponse>;
