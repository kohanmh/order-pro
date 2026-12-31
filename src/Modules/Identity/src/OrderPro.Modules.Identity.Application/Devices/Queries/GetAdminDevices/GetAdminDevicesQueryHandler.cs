using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.AppClients;

using OrderPro.Modules.Identity.Application.Devices.Queries;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

internal sealed class GetAdminDevicesQueryHandler(IDeviceAdminQueryRepository queries)
    : IQueryHandler<GetAdminDevicesQuery, PaginatedResult<DeviceAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<DeviceAdminItemResponse>>> Handle(
        GetAdminDevicesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        Guid? userId = request.UserId is Guid id && id != Guid.Empty ? id : null;

        (int totalCount, IReadOnlyList<DeviceAdminListRow> pageRows) = await queries.GetPageAsync(userId, term, page, pageSize, cancellationToken);
        var rows = pageRows.ToList();
        List<DeviceAdminItemResponse> items =
        [
            .. rows.Select(row => new DeviceAdminItemResponse(
                row.Id,
                row.UserId,
                row.UserMobile,
                row.UserName,
                row.InstallationId,
                DeviceDisplayName.ForList(row.DeviceName),
                DeviceApplication.TryParsePlatform(row.Platform, out DevicePlatform platform)
                    ? DeviceApplication.ToApiName(platform)
                    : row.Platform,
                FormatClientApp(row.AppClient),
                row.DeviceModel,
                row.IsActive,
                row.LastSeenAt,
                row.RegisteredAt))
        ];
        return new PaginatedResult<DeviceAdminItemResponse>(items, page, pageSize, totalCount);
    }

    private static string FormatClientApp(string? value) =>
        AppClientMapping.TryParse(value, out AppClient appClient)
            ? AppClientMapping.ToApiName(appClient)
            : (value ?? string.Empty).Trim().ToLowerInvariant();
}

internal sealed record DeviceAdminListRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid InstallationId,
    string? DeviceName,
    string Platform,
    string? AppClient,
    string? DeviceModel,
    bool IsActive,
    DateTime? LastSeenAt,
    DateTime RegisteredAt);
