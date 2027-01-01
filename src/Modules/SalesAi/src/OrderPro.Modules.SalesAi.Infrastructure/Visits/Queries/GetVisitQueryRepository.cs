using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

namespace OrderPro.Modules.SalesAi.Infrastructure.Visits.Queries;

internal sealed class GetVisitQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetVisitQueryRepository
{
    public async Task<GetVisitRow?> ReadAsync(GetVisitQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                v.Id,
                v.VisitorUserId,
                v.CustomerId,
                v.StoreId,
                v.BriefingId,
                v.OpportunityId,
                v.JourneyRunId,
                v.StartsAtUtc,
                v.EndsAtUtc,
                v.Status,
                v.Channel,
                v.DraftLinesJson,
                v.DraftPreparedAtUtc,
                v.NotifiedAtUtc,
                v.OpenedAtUtc,
                v.CompletedAtUtc,
                v.Outcome,
                v.OutreachJson,
                v.FollowupJson,
                v.MetadataJson,
                v.CreatedAtUtc,
                v.UpdatedAtUtc,
                b.Title AS BriefingTitle,
                o.Title AS OpportunityTitle
            FROM [salesai].VisitSlots AS v
            LEFT JOIN [salesai].Briefings AS b ON b.Id = v.BriefingId
            LEFT JOIN [salesai].Opportunities AS o ON o.Id = v.OpportunityId
            WHERE v.Id = @Id
              AND (@VisitorUserId IS NULL OR v.VisitorUserId = @VisitorUserId)
              AND (@CustomerId IS NULL OR v.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR v.StoreId = @StoreId);
            """;

        GetVisitRow? row = await executor.QuerySingleOrDefaultAsync<GetVisitRow>(QueryConsistency.Strong, "SalesAi.GetVisit.QuerySingleOrDefaultAsync", sql, request, cancellationToken);
        return row;
    }
}
