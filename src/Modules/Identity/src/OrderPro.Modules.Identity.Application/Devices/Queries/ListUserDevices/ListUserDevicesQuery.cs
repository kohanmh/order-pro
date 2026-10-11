using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

public sealed record ListUserDevicesQuery(Guid UserId) : IQuery<UserDeviceList>;
