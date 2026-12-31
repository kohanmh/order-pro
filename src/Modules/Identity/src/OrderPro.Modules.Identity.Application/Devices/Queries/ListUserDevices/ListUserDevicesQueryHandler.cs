using OrderPro.Modules.Identity.Application.Devices.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;

internal sealed class ListUserDevicesQueryHandler(
    IDeviceAdminQueryRepository queries) : IQueryHandler<ListUserDevicesQuery, UserDeviceList>
{
    public async Task<Result<UserDeviceList>> Handle(ListUserDevicesQuery request, CancellationToken cancellationToken)
    {
        int? maxActive = await queries.GetMaxActiveDevicesAsync(request.UserId, cancellationToken);
        IReadOnlyList<UserDeviceRow> rows = await queries.GetUserDevicesAsync(
            request.UserId,
            request.AppClient,
            cancellationToken);
        Guid? allowedDeviceId = await queries.GetAllowedDeviceAsync(request.UserId, cancellationToken);
        int active = 0;
        var items = new List<UserDeviceItem>(rows.Count);
        foreach (UserDeviceRow device in rows)
        {
            if (device.IsActive)
            {
                active++;
            }

            items.Add(new UserDeviceItem(
                device.Id,
                device.InstallationId,
                device.DeviceName,
                Enum.Parse<DevicePlatform>(device.Platform),
                device.IsActive,
                allowedDeviceId == device.Id,
                device.RegisteredAt,
                device.LastSeenAt));
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length > 0)
        {
            items = items
                .Where(item =>
                    item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.InstallationId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (item.DeviceName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || item.Platform.ToString().Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return new UserDeviceList(items, active, DeviceTrustPolicy.NormalizeLimit(maxActive ?? DeviceTrustPolicy.DefaultMaxActiveDevices), allowedDeviceId);
    }
}
