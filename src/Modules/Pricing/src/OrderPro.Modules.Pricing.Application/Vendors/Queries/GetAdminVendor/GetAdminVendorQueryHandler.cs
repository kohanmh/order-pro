using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;

internal sealed class GetAdminVendorQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminVendorQuery, VendorAdminResponse>
{
    public async Task<Result<VendorAdminResponse>> Handle(
        GetAdminVendorQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                v.Id, v.Name, v.Code, v.Phone, v.Address, v.EconomicCode,
                v.ImagePath, v.IsActive, v.CreatedAtUtc, v.RowVersion
            FROM [pricing].Vendors AS v
            WHERE v.Id = @Id;
            """;

        VendorRow? row = await connection.QuerySingleOrDefaultAsync<VendorRow>(sql, new { request.Id });
        return row is null
            ? Result.Failure<VendorAdminResponse>(VendorErrors.NotFound(request.Id))
            : VendorAdminMapping.ToResponse(row, storage);
    }
}
