using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

internal sealed class GetAdminDeviceQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDeviceQuery, DeviceAdminResponse>
{
    public async Task<Result<DeviceAdminResponse>> Handle(
        GetAdminDeviceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                d.Id,
                d.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                d.DeviceId,
                d.DeviceName,
                d.IpAddress,
                d.UserAgent,
                d.IsActive,
                d.IsApproved,
                d.ApprovalRequestedAt,
                d.ApprovedAt,
                d.CreatedAt,
                d.LastSeen
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.Id = d.UserId
            WHERE d.Id = @Id;
            """;

        DeviceAdminResponse? row = await connection.QuerySingleOrDefaultAsync<DeviceAdminResponse>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<DeviceAdminResponse>(DeviceErrors.NotFound);
        }

        return row with { DeviceName = DeviceDisplayName.ForList(row.DeviceName) };
    }
}
