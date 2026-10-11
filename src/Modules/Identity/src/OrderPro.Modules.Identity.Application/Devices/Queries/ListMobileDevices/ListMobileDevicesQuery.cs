using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

public sealed record ListMobileDevicesQuery(
    Guid UserId,
    string? CurrentDeviceId) : IQuery<IReadOnlyList<MobileDeviceResponse>>;
