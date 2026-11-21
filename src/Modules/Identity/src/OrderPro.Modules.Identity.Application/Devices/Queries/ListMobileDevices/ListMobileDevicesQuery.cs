using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

public sealed record ListMobileDevicesQuery(
    Guid UserId,
    AppClient AppClient,
    Guid? CurrentInstallationId = null) : IQuery<MobileDeviceListResponse>;
