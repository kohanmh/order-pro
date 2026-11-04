using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

internal sealed class GetAdminDevicesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDevicesQuery, PaginatedResult<DeviceAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<DeviceAdminItemResponse>>> Handle(
        GetAdminDevicesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.Id = d.UserId
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR LOWER(d.DeviceName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(d.DeviceId) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(d.IpAddress, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.Mobile, '')) LIKE '%' + LOWER(@Search) + '%'
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {baseSql};", new { Search = term });
        string dataSql =
            $"""
            SELECT
                d.Id,
                d.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                d.DeviceId,
                d.DeviceName,
                d.IpAddress,
                d.IsActive,
                d.IsApproved,
                d.LastSeen,
                d.CreatedAt
            {baseSql}
            ORDER BY d.LastSeen DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<DeviceAdminItemResponse> items = (await connection.QueryAsync<DeviceAdminItemResponse>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();
        items = [.. items.Select(item => item with { DeviceName = DeviceDisplayName.ForList(item.DeviceName) })];
        return new PaginatedResult<DeviceAdminItemResponse>(items, page, pageSize, totalCount);
    }
}
