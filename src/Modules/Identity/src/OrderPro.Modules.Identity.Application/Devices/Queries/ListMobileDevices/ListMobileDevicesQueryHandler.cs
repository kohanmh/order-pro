using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

internal sealed class ListMobileDevicesQueryHandler(
    IDeviceRepository devices,
    IRuntimeSettingReader runtimeSettings)
    : IQueryHandler<ListMobileDevicesQuery, MobileDeviceListResponse>
{
    public async Task<Result<MobileDeviceListResponse>> Handle(
        ListMobileDevicesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Device> rows = await devices.ListByUserAsync(request.UserId, cancellationToken);
        string current = (request.CurrentDeviceId ?? string.Empty).Trim();
        int approved = 0;
        bool pending = false;
        MobileDeviceResponse[] items = rows
            .Select(item =>
            {
                bool isCurrent = current.Length > 0
                    && string.Equals(item.DeviceId, current, StringComparison.Ordinal);
                if (item.IsActive && item.IsApproved)
                {
                    approved++;
                }

                if (item.IsActive && !item.IsApproved)
                {
                    pending = true;
                }

                return new MobileDeviceResponse(
                    item.Id,
                    TruncateDeviceId(item.DeviceId),
                    DeviceDisplayName.ForList(item.DeviceName),
                    DeviceApplication.Resolve(item.DeviceName, item.UserAgent),
                    item.IpAddress,
                    item.IsActive,
                    item.IsApproved,
                    isCurrent,
                    item.CreatedAt,
                    item.LastSeen);
            })
            .OrderByDescending(item => item.IsCurrent)
            .ThenByDescending(item => item.IsActive && !item.IsApproved)
            .ThenByDescending(item => item.IsActive)
            .ThenByDescending(item => item.LastSeenAtUtc)
            .ToArray();

        int maxActive = await EffectiveDeviceTrust.MaxActiveAsync(runtimeSettings, cancellationToken);
        return new MobileDeviceListResponse(
            items,
            approved,
            maxActive,
            pending);
    }

    private static string TruncateDeviceId(string value)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length <= 12)
        {
            return text;
        }

        return $"{text[..8]}...{text[^4..]}";
    }
}
