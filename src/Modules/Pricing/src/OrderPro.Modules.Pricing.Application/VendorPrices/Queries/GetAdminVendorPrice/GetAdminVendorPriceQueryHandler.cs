using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;

internal sealed class GetAdminVendorPriceQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorPriceQuery, VendorPriceAdminResponse>
{
    public async Task<Result<VendorPriceAdminResponse>> Handle(
        GetAdminVendorPriceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                p.Id, p.VendorProductId, p.CustomerId, p.StoreId, p.MinimumQuantity,
                p.Price, p.UnitCost, p.ValidFromUtc, p.ValidUntilUtc, p.IsActive,
                p.CreatedAtUtc, p.RowVersion
            FROM [pricing].VendorPrices AS p
            WHERE p.Id = @Id;
            """;

        VendorPriceRow? row = await connection.QuerySingleOrDefaultAsync<VendorPriceRow>(sql, new { request.Id });
        return row is null
            ? Result.Failure<VendorPriceAdminResponse>(VendorPriceErrors.NotFound(request.Id))
            : VendorPriceAdminMapping.ToResponse(row);
    }
}
