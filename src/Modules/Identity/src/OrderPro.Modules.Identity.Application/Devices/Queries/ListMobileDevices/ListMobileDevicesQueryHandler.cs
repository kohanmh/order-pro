using OrderPro.Modules.Identity.Application.Devices.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;

internal sealed class ListMobileDevicesQueryHandler(
    IDeviceAdminQueryRepository queries)
    : IQueryHandler<ListMobileDevicesQuery, MobileDeviceListResponse>
{
    public async Task<Result<MobileDeviceListResponse>> Handle(
        ListMobileDevicesQuery request,
        CancellationToken cancellationToken)
    {
        int? maxActive = await queries.GetMaxActiveDevicesAsync(request.UserId, cancellationToken);
        IReadOnlyList<UserDeviceRow> rows = await queries.GetUserDevicesAsync(
            request.UserId,
            request.AppClient,
            cancellationToken);
        Guid? allowedDeviceId = await queries.GetAllowedDeviceAsync(request.UserId, cancellationToken);
        int active = rows.Count(item => item.IsActive);
        MobileDeviceResponse[] items = rows
            .Select(item =>
            {
                bool isCurrent = request.CurrentInstallationId is Guid current
                    && current != Guid.Empty
                    && item.InstallationId == current;

                return new MobileDeviceResponse(
                    item.Id,
                    item.InstallationId,
                    DeviceDisplayName.ForList(item.DeviceName),
                    DeviceApplication.ToApiName(Enum.Parse<DevicePlatform>(item.Platform)),
                    item.IsActive,
                    allowedDeviceId == item.Id,
                    isCurrent,
                    item.RegisteredAt,
                    item.LastSeenAt);
            })
            .OrderByDescending(item => item.IsCurrent)
            .ThenByDescending(item => item.IsAllowed)
            .ThenByDescending(item => item.IsActive)
            .ThenByDescending(item => item.LastSeenAtUtc)
            .ToArray();

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length > 0)
        {
            items =
            [
                .. items.Where(item =>
                    item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.InstallationId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (item.DeviceName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || item.Platform.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (item.IsActive ? "فعال" : "غیرفعال").Contains(term, StringComparison.OrdinalIgnoreCase))
            ];
        }

        return new MobileDeviceListResponse(
            items,
            active,
            DeviceTrustPolicy.NormalizeLimit(maxActive ?? DeviceTrustPolicy.DefaultMaxActiveDevices),
            allowedDeviceId);
    }
}
