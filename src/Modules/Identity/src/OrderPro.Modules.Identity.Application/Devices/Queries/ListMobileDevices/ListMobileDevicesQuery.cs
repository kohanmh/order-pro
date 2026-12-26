using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

public sealed record ListMobileDevicesQuery(
    Guid UserId,
    AppClient AppClient,
    Guid? CurrentInstallationId = null,
    string SearchTerm = "") : IQuery<MobileDeviceListResponse>;
