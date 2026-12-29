using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionStoreProductIds;

internal sealed class GetPromotionStoreProductIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IStorefrontProductPricing storefrontPricing)
    : IQueryHandler<GetPromotionStoreProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetPromotionStoreProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.StoreUnavailable);
        }

        Result<CatalogStorefrontContext?> scope = await CatalogStorefrontScope.ResolveAsync(
            customerApi, request.UserId, request.CustomerId, request.StoreId, cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(scope.Error);
        }
        if (scope.Value is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        const string sql =
            "SELECT p.Id FROM [catalog].Products AS p WHERE p.IsActive = 1 AND "
            + CatalogStorefrontScope.HasActiveCategorySql + " " + CatalogStorefrontScope.AudienceSql;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid[] catalogIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
            sql,
            CatalogStorefrontScope.AudienceParameters(scope.Value),
            cancellationToken: cancellationToken))).ToArray();
        if (catalogIds.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<Guid[]> eligibleResult = await storefrontPricing.EligibleProductIdsAsync(
            request.StoreId, null, null, catalogIds, null, cancellationToken);
        if (eligibleResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(eligibleResult.Error);
        }

        Guid[] eligibleIds = eligibleResult.Value;
        Guid[] orderedIds = [.. eligibleIds.Distinct().OrderBy(id => id)];
        return Result.Success<IReadOnlyList<Guid>>(orderedIds);
    }
}
