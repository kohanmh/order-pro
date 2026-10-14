using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Visitors;

internal sealed class GetVisitorProfilesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorProfilesQuery, IReadOnlyList<VisitorProfileResponse>>
{
    public async Task<Result<IReadOnlyList<VisitorProfileResponse>>> Handle(
        GetVisitorProfilesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT p.Id, p.UserId, p.Code, p.SupervisorId, p.SalesLineId, p.VendorBranchId,
                   p.IsActive, p.CreatedAtUtc, p.RowVersion
            FROM [fieldsales].VisitorProfiles AS p
            ORDER BY p.Code;
            """;

        List<VisitorProfileMapper.VisitorRow> rows =
            (await connection.QueryAsync<VisitorProfileMapper.VisitorRow>(sql)).AsList();
        return rows.Select(row => VisitorProfileMapper.Map(row)).ToList();
    }
}
