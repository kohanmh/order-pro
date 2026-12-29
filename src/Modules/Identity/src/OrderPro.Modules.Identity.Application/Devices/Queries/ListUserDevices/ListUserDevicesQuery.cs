using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

public sealed record ListUserDevicesQuery(Guid UserId, AppClient AppClient, string SearchTerm = "") : IQuery<UserDeviceList>;
