using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsage;

internal sealed class GetAdminDiscountUsageQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomersClient customers)
    : IQueryHandler<GetAdminDiscountUsageQuery, DiscountUsageAdminResponse>
{
    public async Task<Result<DiscountUsageAdminResponse>> Handle(
        GetAdminDiscountUsageQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                u.Id,
                u.OrderId,
                u.Amount,
                u.CreatedAtUtc,
                u.CustomerId,
                u.DiscountId,
                d.Name AS DiscountName,
                d.Code AS DiscountCode,
                u.PromotionId,
                p.Code AS PromotionCode
            FROM [engagement].DiscountUsages AS u
            LEFT JOIN [engagement].Discounts AS d ON d.Id = u.DiscountId
            LEFT JOIN [engagement].Promotions AS p ON p.Id = u.PromotionId
            WHERE u.Id = @Id;
            """;

        DiscountUsageRow? row = await connection.QuerySingleOrDefaultAsync<DiscountUsageRow>(new CommandDefinition(
            sql,
            new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<DiscountUsageAdminResponse>(DiscountErrors.UsageNotFound(request.Id));
        }

        IReadOnlyDictionary<Guid, string> customerNames = await customers.GetCustomerNamesAsync(
            [row.CustomerId],
            request.AccessToken,
            cancellationToken);

        return DiscountUsageAdminMapping.Map(row, customerNames);
    }
}
