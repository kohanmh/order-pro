using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;

internal sealed class GetAdminVendorPriceQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerLookupClient customerLookup,
    IStoreLookupClient storeLookup,
    ICatalogClient catalog)
    : IQueryHandler<GetAdminVendorPriceQuery, VendorPriceAdminResponse>
{
    public async Task<Result<VendorPriceAdminResponse>> Handle(
        GetAdminVendorPriceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        string sql =
            $"""
            {VendorPriceAdminSql.Select}
            FROM [pricing].VendorPrices AS p
            INNER JOIN [pricing].VendorProducts AS vp ON vp.Id = p.VendorProductId
            LEFT JOIN [pricing].VendorBranches AS b ON b.Id = vp.VendorBranchId
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE p.Id = @Id;
            """;

        VendorPriceRow? row = await connection.QuerySingleOrDefaultAsync<VendorPriceRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<VendorPriceAdminResponse>(VendorPriceErrors.NotFound(request.Id));
        }

        return await VendorPriceAdminMapping.ToResponse(
            row,
            customerLookup,
            storeLookup,
            catalog,
            cancellationToken);
    }
}
