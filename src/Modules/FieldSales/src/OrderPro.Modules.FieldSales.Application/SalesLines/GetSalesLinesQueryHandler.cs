using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

internal sealed class GetSalesLinesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesLinesQuery, IReadOnlyList<SalesLineResponse>>
{
    public async Task<Result<IReadOnlyList<SalesLineResponse>>> Handle(
        GetSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                l.Id,
                l.Name,
                l.Code,
                l.VendorBranchId,
                l.OutSourceId,
                l.IsActive,
                l.CreatedAtUtc,
                l.UpdatedAtUtc,
                l.RowVersion
            FROM [fieldsales].SalesLines AS l
            ORDER BY l.Code;
            """;

        List<SalesLineMapper.SalesLineRow> rows =
            (await connection.QueryAsync<SalesLineMapper.SalesLineRow>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
        return rows.Select(row => SalesLineMapper.Map(row)).ToList();
    }
}
