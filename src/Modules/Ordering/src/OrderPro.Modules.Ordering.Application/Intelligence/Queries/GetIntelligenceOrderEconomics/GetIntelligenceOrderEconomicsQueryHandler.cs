using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrderEconomics;

internal sealed class GetIntelligenceOrderEconomicsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceOrderEconomicsQuery, IntelligenceOrderEconomicsResponse>
{
    public async Task<Result<IntelligenceOrderEconomicsResponse>> Handle(
        GetIntelligenceOrderEconomicsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                o.Id AS OrderId,
                o.SubtotalMinorUnits AS GrossMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.TotalMinorUnits AS NetMinorUnits,
                o.Currency
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId;
            """;

        IntelligenceOrderEconomicsResponse? row =
            await connection.QuerySingleOrDefaultAsync<IntelligenceOrderEconomicsResponse>(new CommandDefinition(sql, new { request.OrderId }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<IntelligenceOrderEconomicsResponse>(OrderErrors.NotFound(request.OrderId))
            : row;
    }
}
