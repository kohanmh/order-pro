using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;

internal sealed class GetAdminSubstitutionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminSubstitutionsQuery, IReadOnlyList<ProductSubstitutionResponse>>
{
    public async Task<Result<IReadOnlyList<ProductSubstitutionResponse>>> Handle(
        GetAdminSubstitutionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                s.Id,
                s.OrderLineId,
                s.SubstituteProductId,
                s.Quantity,
                s.UnitPriceMinorUnits,
                s.Status,
                s.Reason
            FROM [ordering].ProductSubstitutions AS s
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC;
            """;

        List<ProductSubstitutionResponse> rows =
            (await connection.QueryAsync<ProductSubstitutionResponse>(sql)).AsList();
        return rows;
    }
}
