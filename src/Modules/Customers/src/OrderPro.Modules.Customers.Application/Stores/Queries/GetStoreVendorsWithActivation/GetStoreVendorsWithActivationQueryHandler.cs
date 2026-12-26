using OrderPro.Modules.Customers.Domain.Stores;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;

internal sealed class GetStoreVendorsWithActivationQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorsWithActivationQuery, IReadOnlyList<StoreVendorWithActivationResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorWithActivationResponse>>> Handle(
        GetStoreVendorsWithActivationQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string existsSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [customers].Stores WHERE Id = @StoreId
            ) THEN 1 ELSE 0 END;
            """;

        bool exists = await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(existsSql, new { request.StoreId }, cancellationToken: cancellationToken));
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreVendorWithActivationResponse>>(
                StoreErrors.NotFound(request.StoreId));
        }

        const string activeSql =
            """
            SELECT DISTINCT VendorId
            FROM [customers].StoreVendorBranches
            WHERE StoreId = @StoreId;
            """;

        HashSet<Guid> activeVendorIds =
        [
            .. await connection.QueryAsync<Guid>(
                new CommandDefinition(activeSql, new { request.StoreId }, cancellationToken: cancellationToken))
        ];

        IReadOnlyList<ActiveVendorCatalogItem> vendors =
            await pricingClient.ListActiveVendorsAsync(cancellationToken);

        StoreVendorWithActivationResponse[] items =
        [
            .. vendors.Select(vendor => new StoreVendorWithActivationResponse(
                vendor.Id,
                vendor.Name,
                vendor.ImagePath,
                activeVendorIds.Contains(vendor.Id)))
        ];

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return items;
        }

        return items
            .Where(vendor =>
                vendor.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || vendor.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
