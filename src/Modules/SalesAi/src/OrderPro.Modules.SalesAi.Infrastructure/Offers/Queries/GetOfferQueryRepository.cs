using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer;

namespace OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries;

internal sealed class GetOfferQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetOfferQueryRepository
{
    public async Task<GetOfferRow?> ReadAsync(GetOfferQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.UserId,
                o.PolicyId,
                o.OpportunityId,
                o.ProductId,
                o.OfferKind,
                o.TermsJson,
                o.Amount,
                o.ListPrice,
                o.DiscountPercent,
                o.SuggestedQuantity,
                o.Pitch,
                o.Reason,
                o.Status,
                o.ApprovalStatus,
                o.ExpiresAtUtc,
                o.PresentedAtUtc,
                o.AcceptedAtUtc,
                o.AppliedAtUtc,
                o.CreatedAtUtc,
                o.UpdatedAtUtc,
                p.Name AS PolicyName,
                p.Code AS PolicyCode,
                opp.Title AS OpportunityTitle
            FROM [salesai].Offers AS o
            LEFT JOIN [salesai].Policies AS p ON p.Id = o.PolicyId
            LEFT JOIN [salesai].Opportunities AS opp ON opp.Id = o.OpportunityId
            WHERE o.Id = @Id;
            """;

        GetOfferRow? row = await executor.QuerySingleOrDefaultAsync<GetOfferRow>(QueryConsistency.Strong, "SalesAi.GetOffer.QuerySingleOrDefaultAsync", sql, new { request.Id }, cancellationToken);
        return row;
    }
}
