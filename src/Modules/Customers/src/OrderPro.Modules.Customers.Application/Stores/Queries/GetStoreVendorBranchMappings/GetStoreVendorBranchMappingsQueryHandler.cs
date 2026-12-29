using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchMappings;

internal sealed class GetStoreVendorBranchMappingsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreVendorBranchMappingsQuery, IReadOnlyList<StoreVendorBranchMappingResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorBranchMappingResponse>>> Handle(
        GetStoreVendorBranchMappingsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Array.Empty<StoreVendorBranchMappingResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT svb.[VendorBranchId], svb.[VendorId]
            FROM [customers].[StoreVendorBranches] AS svb
            WHERE svb.[StoreId] = @StoreId
              AND svb.[VendorBranchId] <> @EmptyId
              AND svb.[VendorId] <> @EmptyId;
            """;

        StoreVendorBranchMappingResponse[] rows =
        [
            .. await connection.QueryAsync<StoreVendorBranchMappingResponse>(
                new CommandDefinition(
                    sql,
                    new { request.StoreId, EmptyId = Guid.Empty },
                    cancellationToken: cancellationToken))
        ];

        bool ambiguous = rows
            .GroupBy(row => row.VendorId)
            .Any(group => group.Select(row => row.VendorBranchId).Distinct().Skip(1).Any());
        if (ambiguous)
        {
            return Result.Failure<IReadOnlyList<StoreVendorBranchMappingResponse>>(CustomerErrors.OrderableBranchAmbiguous);
        }

        return rows;
    }
}
