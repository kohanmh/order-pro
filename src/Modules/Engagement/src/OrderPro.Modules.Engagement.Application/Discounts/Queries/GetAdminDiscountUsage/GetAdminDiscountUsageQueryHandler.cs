using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsage;

internal sealed class GetAdminDiscountUsageQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDiscountUsageQuery, DiscountUsageAdminResponse>
{
    public async Task<Result<DiscountUsageAdminResponse>> Handle(
        GetAdminDiscountUsageQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT u.Id, u.PromotionId, u.DiscountId, u.OrderId, u.CustomerId, u.Amount,
                   u.Description, u.CreatedBy, u.CreatedAtUtc,
                   d.Code AS DiscountCode, d.Name AS DiscountName
            FROM [engagement].DiscountUsages AS u
            LEFT JOIN [engagement].Discounts AS d ON d.Id = u.DiscountId
            WHERE u.Id = @Id;
            """;
        DiscountUsageAdminResponse? row =
            await connection.QuerySingleOrDefaultAsync<DiscountUsageAdminResponse>(sql, new { request.Id });
        return row is null
            ? Result.Failure<DiscountUsageAdminResponse>(DiscountErrors.UsageNotFound(request.Id))
            : row;
    }
}
