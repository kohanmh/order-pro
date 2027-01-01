using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy;

namespace OrderPro.Modules.SalesAi.Infrastructure.Policies.Queries;

internal sealed class GetSalesPolicyQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetSalesPolicyQueryRepository
{
    public async Task<SalesPolicyResponse?> ReadAsync(GetSalesPolicyQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.Id,
                p.Code,
                p.Name,
                p.Description,
                p.RuleJson,
                p.IsActive,
                p.Priority,
                p.MaxDiscountPercent,
                p.MaxOffersPerDay,
                p.MinCartAmount,
                p.RequireInStock,
                p.AllowReplenish,
                p.AllowAbandonedCart,
                p.AllowWinback,
                p.AllowCrossSell,
                p.AllowUpsellPack,
                p.AllowVolumeLadder,
                p.AllowBasketDeal,
                p.AllowCreditOffer,
                p.MaxCreditTermsDays,
                p.WinbackIdleDays,
                p.ReplenishCycleFactor,
                p.RfmLabelsIncludeJson,
                p.RfmLabelsExcludeJson,
                p.CreatedAtUtc,
                p.UpdatedAtUtc
            FROM [salesai].Policies AS p
            WHERE p.Id = @Id;
            """;

        SalesPolicyResponse? row = await executor.QuerySingleOrDefaultAsync<SalesPolicyResponse>(QueryConsistency.Eventual, "SalesAi.GetSalesPolicy.QuerySingleOrDefaultAsync", sql, new { request.Id }, cancellationToken);
        return row;
    }
}
