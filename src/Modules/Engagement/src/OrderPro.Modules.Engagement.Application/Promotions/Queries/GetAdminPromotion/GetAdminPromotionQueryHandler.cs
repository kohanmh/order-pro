using OrderPro.Modules.Engagement.Domain.Promotions;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotion;

internal sealed class GetAdminPromotionQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminPromotionQuery, PromotionAdminResponse>
{
    public async Task<Result<PromotionAdminResponse>> Handle(
        GetAdminPromotionQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT p.Id, p.Code, p.ValueKind, p.Value, p.MinimumAmount, p.UsageLimit, p.ReservedUses,
                   p.CommittedUses, p.Budget, p.ReservedBudget, p.CommittedBudget, p.StartsAtUtc,
                   p.EndsAtUtc, p.IsActive, p.RowVersion
            FROM [engagement].Promotions AS p
            WHERE p.Id = @Id;
            """;
        PromotionAdminRow? row = await connection.QuerySingleOrDefaultAsync<PromotionAdminRow>(new CommandDefinition(
            sql,
            new { request.Id }, cancellationToken: cancellationToken));
        return row is null
            ? Result.Failure<PromotionAdminResponse>(PromotionErrors.NotFound(request.Id))
            : PromotionAdminMapping.ToResponse(row);
    }
}
