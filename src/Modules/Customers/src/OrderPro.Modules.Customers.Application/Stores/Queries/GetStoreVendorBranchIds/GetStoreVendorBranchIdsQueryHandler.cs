using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;

internal sealed class GetStoreVendorBranchIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreVendorBranchIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetStoreVendorBranchIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Array.Empty<Guid>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT svb.[VendorBranchId]
            FROM [customers].[StoreVendorBranches] AS svb
            WHERE svb.[StoreId] = @StoreId
              AND svb.[VendorBranchId] <> @EmptyId;
            """;

        List<Guid> branchIds = (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new { request.StoreId, EmptyId = Guid.Empty },
                cancellationToken: cancellationToken))).AsList();

        return branchIds;
    }
}
