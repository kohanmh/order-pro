using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

public sealed record MobileDeviceResponse(
    Guid Id,
    string DeviceName,
    bool IsActive,
    bool IsApproved,
    bool IsCurrent,
    DateTime LastSeenAtUtc);

public sealed record ListMobileDevicesQuery(Guid UserId, string? CurrentDeviceId) : IQuery<IReadOnlyList<MobileDeviceResponse>>;

internal sealed class ListMobileDevicesQueryHandler(IDeviceRepository devices)
    : IQueryHandler<ListMobileDevicesQuery, IReadOnlyList<MobileDeviceResponse>>
{
    public async Task<Result<IReadOnlyList<MobileDeviceResponse>>> Handle(
        ListMobileDevicesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Device> rows = await devices.ListByUserAsync(request.UserId, cancellationToken);
        string current = (request.CurrentDeviceId ?? string.Empty).Trim();
        return rows
            .Select(item => new MobileDeviceResponse(
                item.Id,
                item.DeviceName,
                item.IsActive,
                item.IsApproved,
                current.Length > 0 && string.Equals(item.DeviceId, current, StringComparison.Ordinal),
                item.LastSeen))
            .ToArray();
    }
}
