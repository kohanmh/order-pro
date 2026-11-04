using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;

internal sealed class GetAdminDiscountQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalogClient,
    ICustomersClient customersClient,
    IPricingClient pricingClient)
    : IQueryHandler<GetAdminDiscountQuery, DiscountAdminResponse>
{
    public async Task<Result<DiscountAdminResponse>> Handle(
        GetAdminDiscountQuery request,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
                   d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
                   d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity,
                   d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion
            FROM [engagement].Discounts AS d
            WHERE d.Id = @Id
              AND (@Category IS NULL OR d.Category = @Category);
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        DiscountDataRow? row = await connection.QuerySingleOrDefaultAsync<DiscountDataRow>(
            sql,
            new { request.Id, Category = request.Category?.ToString() });
        if (row is null)
        {
            return Result.Failure<DiscountAdminResponse>(DiscountErrors.NotFound(request.Id));
        }

        IReadOnlyList<DiscountAdminResponse> mapped =
            await GetAdminDiscountsQueryHandler.MapAsync(
                connection,
                [row],
                catalogClient,
                customersClient,
                pricingClient,
                request.AccessToken,
                cancellationToken);
        return mapped[0];
    }
}
