using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.GetRfm;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;
using OrderPro.Modules.MarketingIntel.Application.Rfm.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Rfm.Queries;

internal sealed class RfmQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IRfmQueryRepository
{
    public async Task<GetRfmRow?> GetRfmAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                r.Id,
                r.CustomerId,
                r.UserId,
                r.RecencyDays,
                r.Frequency,
                r.Monetary,
                r.RScore,
                r.FScore,
                r.MScore,
                r.SegmentLabel,
                r.ComputedAtUtc
            FROM [marketingintel].[CustomerRfms] AS r
            WHERE r.Id = @Id;
            """;

        GetRfmRow? row = await executor.QuerySingleOrDefaultAsync<GetRfmRow>(
            QueryConsistency.Strong, "MarketingIntel.GetRfm", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<IReadOnlyList<ListRfmRow>> ListRfmAsync(string? search, bool hasCustomerMatch, Guid[] matchedCustomerIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                r.Id,
                r.CustomerId,
                r.Frequency,
                r.Monetary,
                r.RScore,
                r.FScore,
                r.MScore,
                r.SegmentLabel,
                r.ComputedAtUtc
            FROM [marketingintel].[CustomerRfms] AS r
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(r.SegmentLabel) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds)
                  )
            ORDER BY r.ComputedAtUtc DESC, r.Id DESC;
            """;

        IReadOnlyList<ListRfmRow> rows = await executor.QueryAsync<ListRfmRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListRfm", sql,
                new
                {
                    Search = search,
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
                }, cancellationToken);
        return rows;
    }
}
