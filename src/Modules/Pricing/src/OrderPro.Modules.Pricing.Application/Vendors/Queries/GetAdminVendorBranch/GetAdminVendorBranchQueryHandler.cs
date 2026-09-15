using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranch;

internal sealed class GetAdminVendorBranchQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorBranchQuery, VendorBranchAdminResponse>
{
    public async Task<Result<VendorBranchAdminResponse>> Handle(
        GetAdminVendorBranchQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT b.Id, b.VendorId, b.Name, b.Code, b.Phone, b.Address, b.IsActive, b.RowVersion
            FROM [pricing].VendorBranches AS b
            WHERE b.Id = @Id;

            SELECT VendorBranchId, Kind, MethodId
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE VendorBranchId = @Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(sql, new { request.Id });
        BranchRow? row = await grid.ReadSingleOrDefaultAsync<BranchRow>();
        List<RestrictionRow> restrictions = (await grid.ReadAsync<RestrictionRow>()).AsList();
        return row is null
            ? Result.Failure<VendorBranchAdminResponse>(VendorBranchErrors.NotFound(request.Id))
            : VendorBranchAdminMapping.ToResponse(row, restrictions);
    }
}
