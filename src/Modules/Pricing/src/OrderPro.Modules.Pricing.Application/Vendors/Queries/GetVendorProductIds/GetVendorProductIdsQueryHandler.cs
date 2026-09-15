using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorProductIds;

internal sealed class GetVendorProductIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVendorProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetVendorProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string vendorSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [pricing].Vendors WHERE Id = @VendorId AND IsActive = 1
            ) THEN 1 ELSE 0 END;
            """;

        bool exists = await connection.ExecuteScalarAsync<bool>(vendorSql, new { request.VendorId });
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<Guid>>(VendorErrors.NotFound(request.VendorId));
        }

        const string sql =
            """
            SELECT DISTINCT vp.ProductId
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
            WHERE vb.VendorId = @VendorId
              AND vb.IsActive = 1
              AND vp.IsActive = 1
            ORDER BY vp.ProductId;
            """;

        List<Guid> ids = (await connection.QueryAsync<Guid>(sql, new { request.VendorId })).AsList();
        return ids;
    }
}
