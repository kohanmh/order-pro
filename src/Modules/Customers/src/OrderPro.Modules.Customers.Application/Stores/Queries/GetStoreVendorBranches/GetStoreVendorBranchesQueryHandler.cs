using OrderPro.Modules.Customers.Domain.Stores;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

internal sealed class GetStoreVendorBranchesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorBranchesQuery, IReadOnlyList<StoreVendorBranchResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorBranchResponse>>> Handle(
        GetStoreVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string existsSql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM [customers].Stores WHERE Id = @StoreId) THEN 1 ELSE 0 END;";
        bool exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(existsSql, new { request.StoreId }, cancellationToken: cancellationToken));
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

        List<StoreVendorBranchSqlRow> rows =
            (await connection.QueryAsync<StoreVendorBranchSqlRow>(new CommandDefinition(sql, new { request.StoreId }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, VendorBranchLookup> names = await StoreVendorBranchNameComposer.LoadAsync(
            pricingClient,
            rows.Select(item => item.VendorBranchId),
            cancellationToken);

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        StoreVendorBranchResponse[] items =
        [
            .. rows.Select(item =>
            {
                (string vendorName, string vendorBranchName, string vendorBranchCode) =
                    StoreVendorBranchNameComposer.Names(names, item.VendorBranchId);
                return new StoreVendorBranchResponse(
                    item.Id,
                    item.StoreId,
                    item.VendorId,
                    item.VendorBranchId,
                    vendorName,
                    vendorBranchName,
                    vendorBranchCode);
            })
        ];

        if (term.Length == 0)
        {
            return items;
        }

        return items
            .Where(item =>
                item.VendorName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.VendorBranchId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
