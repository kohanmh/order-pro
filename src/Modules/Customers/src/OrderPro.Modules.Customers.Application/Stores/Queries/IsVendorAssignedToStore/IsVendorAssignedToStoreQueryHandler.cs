using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.IsVendorAssignedToStore;

internal sealed class IsVendorAssignedToStoreQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<IsVendorAssignedToStoreQuery, bool>
{
    public async Task<Result<bool>> Handle(
        IsVendorAssignedToStoreQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty || request.VendorId == Guid.Empty)
        {
            return false;
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].[StoreVendorBranches]
                WHERE [StoreId] = @StoreId AND [VendorId] = @VendorId
            ) THEN 1 ELSE 0 END AS bit);
            """;

        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { request.StoreId, request.VendorId },
            cancellationToken: cancellationToken));
    }
}
