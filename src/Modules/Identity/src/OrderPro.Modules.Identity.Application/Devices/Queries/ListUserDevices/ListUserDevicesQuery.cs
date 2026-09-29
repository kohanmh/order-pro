using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

public sealed record UserDeviceItem(
    Guid Id,
    string DeviceId,
    string DeviceName,
    string? IpAddress,
    bool IsActive,
    bool IsApproved,
    DateTime? ApprovedAt,
    DateTime LastSeen);

public sealed record UserDeviceList(IReadOnlyList<UserDeviceItem> Devices, int ApprovedCount, int MaxActiveDevices, bool HasPending);

public sealed record ListUserDevicesQuery(Guid UserId) : IQuery<UserDeviceList>;

internal sealed class ListUserDevicesQueryHandler(IDeviceRepository devices) : IQueryHandler<ListUserDevicesQuery, UserDeviceList>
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

        return new UserDeviceList(items, approved, DeviceTrustPolicy.DefaultMaxActiveDevices, pending);
    }
}
