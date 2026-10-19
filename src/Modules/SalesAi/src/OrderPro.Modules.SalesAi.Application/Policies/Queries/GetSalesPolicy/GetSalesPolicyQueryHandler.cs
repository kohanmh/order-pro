using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy;

internal sealed class GetSalesPolicyQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesPolicyQuery, SalesPolicyResponse>
{
    public async Task<Result<SalesPolicyResponse>> Handle(
        GetSalesPolicyQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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

        SalesPolicyResponse? row = await connection.QuerySingleOrDefaultAsync<SalesPolicyResponse>(sql, new { request.Id });
        return row is null
            ? Result.Failure<SalesPolicyResponse>(SalesAiErrors.NotFound)
            : row;
    }
}
