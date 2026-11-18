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
        Guid? userId = request.UserId is Guid id && id != Guid.Empty ? id : null;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.Id = d.UserId
            WHERE
                (@UserId IS NULL OR d.UserId = @UserId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR LOWER(d.DeviceName) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(d.DeviceId) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(d.IpAddress, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.Mobile, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.Username, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.Email, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.FirstName, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.LastName, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                        LIKE '%' + LOWER(@Search) + '%'
                    OR CONVERT(nvarchar(36), d.UserId) LIKE '%' + @Search + '%'
                )
            """;

        var parameters = new
        {
            Search = term,
            UserId = userId,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {baseSql};", parameters);
        string dataSql =
            $"""
            SELECT
                d.Id,
                d.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                d.DeviceId,
                d.DeviceName,
                d.UserAgent,
                d.IpAddress,
                d.IsActive,
                d.IsApproved,
                d.LastSeen,
                d.CreatedAt
            {baseSql}
            ORDER BY d.LastSeen DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<DeviceAdminListRow> rows = (await connection.QueryAsync<DeviceAdminListRow>(
            dataSql,
            parameters)).AsList();
        List<DeviceAdminItemResponse> items =
        [
            .. rows.Select(row => new DeviceAdminItemResponse(
                row.Id,
                row.UserId,
                row.UserMobile,
                row.UserName,
                row.DeviceId,
                DeviceDisplayName.ForList(row.DeviceName),
                DeviceApplication.Resolve(row.DeviceName, row.UserAgent),
                row.IpAddress,
                row.IsActive,
                row.IsApproved,
                row.LastSeen,
                row.CreatedAt))
        ];
        return new PaginatedResult<DeviceAdminItemResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record DeviceAdminListRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string DeviceId,
    string DeviceName,
    string UserAgent,
    string? IpAddress,
    bool IsActive,
    bool IsApproved,
    DateTime LastSeen,
    DateTime CreatedAt);

