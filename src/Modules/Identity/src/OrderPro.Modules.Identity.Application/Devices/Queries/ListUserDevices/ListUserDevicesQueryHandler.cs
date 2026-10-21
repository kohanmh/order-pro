using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

internal sealed class ListUserDevicesQueryHandler(
    IDeviceRepository devices,
    IRuntimeSettingReader runtimeSettings) : IQueryHandler<ListUserDevicesQuery, UserDeviceList>
{
    public async Task<Result<UserDeviceList>> Handle(ListUserDevicesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<Device> rows = await devices.ListByUserAsync(request.UserId, cancellationToken);
        int approved = 0;
        bool pending = false;
        var items = new List<UserDeviceItem>(rows.Count);
        foreach (Device device in rows)
        {
            if (device.IsActive && device.IsApproved)
            {
                approved++;
            }

            if (device.IsActive && !device.IsApproved)
            {
                pending = true;
            }

            items.Add(new UserDeviceItem(
                device.Id,
                device.DeviceId,
                device.DeviceName,
                device.IpAddress,
                device.IsActive,
                device.IsApproved,
                device.ApprovedAt,
                device.LastSeen));
        }

        int maxActive = await EffectiveDeviceTrust.MaxActiveAsync(runtimeSettings, cancellationToken);
        return new UserDeviceList(items, approved, maxActive, pending);
    }
}
