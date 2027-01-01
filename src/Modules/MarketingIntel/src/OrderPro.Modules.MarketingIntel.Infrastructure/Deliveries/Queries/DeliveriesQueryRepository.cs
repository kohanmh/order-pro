using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Deliveries.Queries;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Deliveries.Queries;

internal sealed class DeliveriesQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IDeliveriesQueryRepository
{
    public Task<IReadOnlyList<OperationalRecord>> ListOperationalDeliveriesAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) Id, N'deliveries' AS Kind, Status AS Label, UpdatedAtUtc AS OccurredAtUtc
            FROM [marketingintel].[ChannelDeliveryLogs]
            ORDER BY UpdatedAtUtc DESC;
            """;
        return executor.QueryAsync<OperationalRecord>(
            QueryConsistency.Eventual, "MarketingIntel.ListOperationalDeliveries", sql, null, cancellationToken);
    }
}
