using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;

namespace OrderPro.Modules.SalesAi.Infrastructure.Briefings.Queries;

internal sealed class GetBriefingQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetBriefingQueryRepository
{
    public async Task<GetBriefingRow?> ReadAsync(GetBriefingQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                b.Id,
                b.VisitorUserId,
                b.CreatedBy,
                b.BriefingDate,
                b.Title,
                b.Notes,
                b.Body,
                b.RevenueTarget,
                b.MaxDiscountPercent,
                b.PushBrandsJson,
                b.PushProductIdsJson,
                b.MandatoryProductIdsJson,
                b.PromoOfWeek,
                b.PriorityCustomerIdsJson,
                b.PriorityStoreIdsJson,
                b.IsPublished,
                b.CreatedAtUtc,
                b.UpdatedAtUtc
            FROM [salesai].Briefings AS b
            WHERE b.Id = @Id;
            """;

        GetBriefingRow? row = await executor.QuerySingleOrDefaultAsync<GetBriefingRow>(QueryConsistency.Eventual, "SalesAi.GetBriefing.QuerySingleOrDefaultAsync", sql, new { request.Id }, cancellationToken);
        return row;
    }
}
