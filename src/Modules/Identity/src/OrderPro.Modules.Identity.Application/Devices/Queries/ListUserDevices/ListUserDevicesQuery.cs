using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

public sealed record ListUserDevicesQuery(Guid UserId, AppClient AppClient) : IQuery<UserDeviceList>;
