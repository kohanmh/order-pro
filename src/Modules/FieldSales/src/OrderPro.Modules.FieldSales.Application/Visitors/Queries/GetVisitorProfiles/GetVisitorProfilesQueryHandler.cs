using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

internal sealed class GetVisitorProfilesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users)
    : IQueryHandler<GetVisitorProfilesQuery, IReadOnlyList<VisitorProfileListItemResponse>>
{
    public async Task<Result<IReadOnlyList<VisitorProfileListItemResponse>>> Handle(
        GetVisitorProfilesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                p.Id,
                p.UserId,
                p.Code,
                p.SupervisorId,
                supervisor.Code AS SupervisorName,
                p.SalesLineId,
                line.Name AS SalesLineName,
                p.VendorBranchId,
                p.OutSourceId,
                p.IsActive,
                p.CreatedAtUtc,
                p.RowVersion
            FROM [fieldsales].VisitorProfiles AS p
            LEFT JOIN [fieldsales].VisitorProfiles AS supervisor ON supervisor.Id = p.SupervisorId
            LEFT JOIN [fieldsales].SalesLines AS line ON line.Id = p.SalesLineId
            ORDER BY p.Code;
            """;

        List<VisitorListRow> rows = (await connection.QueryAsync<VisitorListRow>(sql)).AsList();
        if (rows.Count == 0)
        {
            return Array.Empty<VisitorProfileListItemResponse>();
        }

        Guid[] userIds = [.. rows.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            userIds,
            request.AccessToken,
            cancellationToken);

        return rows.Select(row => Map(row, userNames)).ToList();
    }

    private static VisitorProfileListItemResponse Map(
        VisitorListRow row,
        IReadOnlyDictionary<Guid, string> userNames)
    {
        userNames.TryGetValue(row.UserId, out string? userName);

        return new VisitorProfileListItemResponse(
            row.Id,
            new VisitorNamedRef(row.UserId, userName ?? string.Empty),
            row.Code,
            row.SupervisorId is Guid supervisorId
                ? new VisitorNamedRef(supervisorId, row.SupervisorName ?? string.Empty)
                : null,
            row.SalesLineId is Guid salesLineId
                ? new VisitorNamedRef(salesLineId, row.SalesLineName ?? string.Empty)
                : null,
            row.VendorBranchId,
            row.OutSourceId,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));
    }

    private sealed record VisitorListRow(
        Guid Id,
        Guid UserId,
        string Code,
        Guid? SupervisorId,
        string? SupervisorName,
        Guid? SalesLineId,
        string? SalesLineName,
        Guid? VendorBranchId,
        decimal? OutSourceId,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
