using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

internal sealed class ListUserDevicesQueryHandler(
    IDeviceRepository devices,
    IDeviceAccessControlRepository accessControls,
    IUserRepository users) : IQueryHandler<ListUserDevicesQuery, UserDeviceList>
{
    public async Task<Result<UserDeviceList>> Handle(ListUserDevicesQuery request, CancellationToken cancellationToken)
    {
        User? user = await users.GetAsync(request.UserId, cancellationToken);
        IReadOnlyList<Device> rows = await devices.ListByUserAsync(
            request.UserId,
            request.AppClient,
            cancellationToken);
        DeviceAccessControl? access = await accessControls.GetAsync(request.UserId, cancellationToken);
        Guid? allowedDeviceId = access?.AllowedDeviceId;
        int active = 0;
        var items = new List<UserDeviceItem>(rows.Count);
        foreach (Device device in rows)
        {
            if (device.IsActive)
            {
                active++;
            }

            items.Add(new UserDeviceItem(
                device.Id,
                device.InstallationId,
                device.DeviceName,
                device.Platform,
                device.IsActive,
                allowedDeviceId == device.Id,
                device.RegisteredAt,
                device.LastSeenAt));
        }

        return new UserDeviceList(items, active, DevicePolicy.MaxActive(user), allowedDeviceId);
    }
}
