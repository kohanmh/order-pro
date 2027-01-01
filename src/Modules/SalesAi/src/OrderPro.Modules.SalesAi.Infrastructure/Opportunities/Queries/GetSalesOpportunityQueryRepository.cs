using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

namespace OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries;

internal sealed class GetSalesOpportunityQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetSalesOpportunityQueryRepository
{
    public async Task<GetSalesOpportunityRow?> ReadAsync(GetSalesOpportunityQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.UserId,
                o.ProductId,
                o.OpportunityType,
                o.Title,
                o.Reason,
                o.Score,
                o.Status,
                o.MetadataJson,
                o.DetectedAtUtc,
                o.ExpiresAtUtc,
                o.Source,
                o.CreatedAtUtc
            FROM [salesai].Opportunities AS o
            WHERE o.Id = @Id;
            """;

        GetSalesOpportunityRow? row = await executor.QuerySingleOrDefaultAsync<GetSalesOpportunityRow>(QueryConsistency.Eventual, "SalesAi.GetSalesOpportunity.QuerySingleOrDefaultAsync", sql, new { request.Id }, cancellationToken);
        return row;
    }
}
