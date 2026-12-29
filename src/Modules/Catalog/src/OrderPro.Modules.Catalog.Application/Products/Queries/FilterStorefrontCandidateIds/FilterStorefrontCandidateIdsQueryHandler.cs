using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.FilterStorefrontCandidateIds;

internal sealed class FilterStorefrontCandidateIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi)
    : IQueryHandler<FilterStorefrontCandidateIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        FilterStorefrontCandidateIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] requested = IdentifierNormalizer.DistinctPreserve(request.ProductIds);
        if (requested.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] brandIds = [.. (request.BrandIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        Guid[] vendorIds = [.. (request.VendorIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        Guid[] categoryIds = [.. (request.CategoryIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        bool sortByPrice = string.Equals(request.SortBy, "price", StringComparison.OrdinalIgnoreCase);
        bool sortPriceDescending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string productSql =
            """
            SELECT
                p.[Id] AS Id,
                p.[Name] AS Name,
                p.[BasePrice] AS BasePrice,
                p.[MinOrderQuantity] AS MinOrderQuantity,
                p.[MaxOrderQuantity] AS MaxOrderQuantity,
                p.[PackSize] AS PackSize,
                p.[BrandId] AS BrandId,
                p.[VendorID] AS VendorId
            FROM [catalog].[Products] AS p
            WHERE p.[IsActive] = 1
              AND p.[Id] IN @Ids;
            """;

        List<CandidateRow> rows = (await connection.QueryAsync<CandidateRow>(
            new CommandDefinition(productSql, new { Ids = requested }, cancellationToken: cancellationToken))).AsList();
        if (rows.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        HashSet<Guid>? categoryMatches = null;
        if (categoryIds.Length > 0)
        {
            const string categorySql =
                """
                SELECT DISTINCT pc.[ProductId]
                FROM [catalog].[ProductCategories] AS pc
                WHERE pc.[ProductId] IN @Ids
                  AND pc.[CategoryId] IN @CategoryIds;
                """;
            categoryMatches =
            [
                .. await connection.QueryAsync<Guid>(new CommandDefinition(
                    categorySql,
                    new { Ids = requested, CategoryIds = categoryIds },
                    cancellationToken: cancellationToken))
            ];
        }

        HashSet<Guid>? activeBrandIds = null;
        if (brandIds.Length > 0)
        {
            const string brandSql =
                """
                SELECT b.[Id]
                FROM [catalog].[Brands] AS b
                WHERE b.[IsActive] = 1
                  AND b.[Id] IN @BrandIds;
                """;
            activeBrandIds =
            [
                .. await connection.QueryAsync<Guid>(new CommandDefinition(
                    brandSql,
                    new { BrandIds = brandIds },
                    cancellationToken: cancellationToken))
            ];
        }

        HashSet<Guid> vendorFilter = vendorIds.Length == 0 ? [] : [.. vendorIds];
        var byId = rows.ToDictionary(row => row.Id);
        Guid[] filtered =
        [
            .. requested.Where(id =>
            {
                if (!byId.TryGetValue(id, out CandidateRow? row))
                {
                    return false;
                }

                if (activeBrandIds is not null
                    && (row.BrandId is not Guid brandId || !activeBrandIds.Contains(brandId)))
                {
                    return false;
                }

                if (vendorFilter.Count > 0
                    && (row.VendorId is not Guid vendorId || !vendorFilter.Contains(vendorId)))
                {
                    return false;
                }

                return categoryMatches is null || categoryMatches.Contains(id);
            })
        ];
        if (filtered.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId: null,
            visitorVendorBranchId: null,
            filtered,
            visitorProductIds: null,
            cancellationToken);
        if (resolvedScope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(resolvedScope.Error);
        }

        StoreProductScope scope = resolvedScope.Value;
        if (vendorFilter.Count > 0)
        {
            scope = scope.RestrictToVendors(vendorFilter);
        }

        filtered = [.. filtered.Where(scope.ProductIds.Contains)];
        if (filtered.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        StorefrontOrderRow[] orderRows =
        [
            .. filtered.Select(id =>
            {
                CandidateRow row = byId[id];
                return new StorefrontOrderRow(
                    row.Id,
                    row.Name ?? string.Empty,
                    row.BasePrice,
                    row.MinOrderQuantity,
                    row.PackSize,
                    row.MaxOrderQuantity);
            })
        ];

        ProductCardResponse[] rankingCards =
        [
            .. orderRows.Select(row => new ProductCardResponse
            {
                Id = row.Id,
                MinOrderQuantity = row.MinOrderQuantity,
                MaxOrderQuantity = row.MaxOrderQuantity,
                PackSize = row.PackSize,
                FirstValidOrderQuantity = Product.FirstPackMultiple(
                    row.MinOrderQuantity,
                    Math.Max(1, row.PackSize))
            })
        ];

        Result<IReadOnlyList<ProductCardResponse>> rankedLookup = await StorefrontStock.ApplyAsync(
            inventoryApi,
            request.StoreId,
            StorefrontProductPricing.CompleteOfferDetails(rankingCards, scope),
            cancellationToken);
        if (rankedLookup.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(rankedLookup.Error);
        }

        IReadOnlyList<ProductCardResponse> rankedStock = rankedLookup.Value;

        var stockGroups = rankedStock.ToDictionary(
            card => card.Id,
            card => StorefrontOrdering.StockGroup(card.InStock));

        Guid[] ordered = sortByPrice
            ? StorefrontOrdering.Order(orderRows, stockGroups, sortByPrice: true, sortPriceDescending)
            : StorefrontOrdering.OrderPreservingInput(filtered, stockGroups);

        return Result.Success<IReadOnlyList<Guid>>(ordered);
    }

    private sealed record CandidateRow(
        Guid Id,
        string? Name,
        decimal BasePrice,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        Guid? BrandId,
        Guid? VendorId);
}
