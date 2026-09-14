using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

internal sealed class GetStoreVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreVendorBranchesQuery, IReadOnlyList<StoreVendorBranchResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorBranchResponse>>> Handle(
        GetStoreVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string existsSql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM [customers].Stores WHERE Id = @StoreId) THEN 1 ELSE 0 END;";
        bool exists = await connection.ExecuteScalarAsync<bool>(existsSql, new { request.StoreId });
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreVendorBranchResponse>>(StoreErrors.NotFound(request.StoreId));
        }

        const string sql =
            """
            SELECT Id, StoreId, VendorId, VendorBranchId
            FROM [customers].StoreVendorBranches
            WHERE StoreId = @StoreId
            ORDER BY VendorId;
            """;

        List<StoreVendorBranchResponse> items =
            (await connection.QueryAsync<StoreVendorBranchResponse>(sql, new { request.StoreId })).AsList();

        return items;
    }
}
