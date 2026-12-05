using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAssignedVendorIdsForStore;

internal sealed class GetAssignedVendorIdsForStoreQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAssignedVendorIdsForStoreQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetAssignedVendorIdsForStoreQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Array.Empty<Guid>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT [VendorId]
            FROM [customers].[StoreVendorBranches]
            WHERE [StoreId] = @StoreId AND [VendorId] <> '00000000-0000-0000-0000-000000000000';
            """;

        IReadOnlyList<Guid> vendorIds =
        [
            .. await connection.QueryAsync<Guid>(new CommandDefinition(
                sql,
                new { request.StoreId },
                cancellationToken: cancellationToken))
        ];

        return vendorIds.ToArray();
    }
}
