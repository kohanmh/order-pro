using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductSubstitutes;

internal sealed class GetProductSubstitutesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IStorageProvider storage)
    : IQueryHandler<GetProductSubstitutesQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetProductSubstitutesQuery request,
        CancellationToken cancellationToken)
    {
        int limit = Math.Clamp(request.Limit, 1, 10);
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.ContextRequired);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(storefront.Error);
        }

        if (storefront.Value is null)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.StoreNotAllowed);
        }

        if (request.VisitorProductIds is { Count: 0 })
        {
            return Array.Empty<ProductCardResponse>();
        }

        StoreProductScope storeProducts = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId: null,
            request.VisitorVendorBranchId,
            productIds: null,
            request.VisitorProductIds,
            cancellationToken);
        if (storeProducts.ProductIds.Length == 0)
        {
            return Array.Empty<ProductCardResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<ProductCardRow> sourceRows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, [request.Id], cancellationToken: cancellationToken);
        if (sourceRows.Count == 0)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.NotFound(request.Id));
        }

        ProductCardRow source = sourceRows[0];
        const string categorySql =
            """
            SELECT CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId = @Id
            """;
        Guid[] categoryIds = (await connection.QueryAsync<Guid>(new CommandDefinition(categorySql, new { request.Id }, cancellationToken: cancellationToken))).AsList().ToArray();

        bool hasCategories = categoryIds.Length > 0;
        string sql =
            $"""
            SELECT
                {CatalogProductComposer.CardColumns}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1
                AND {CatalogStorefrontScope.HasActiveCategorySql}
                AND p.Id <> @Id
                AND p.Id IN (
                    SELECT CAST([value] AS uniqueidentifier)
                    FROM OPENJSON(@StoreProductIds)
                )
                AND (
                    (@BrandId IS NOT NULL AND p.BrandId = @BrandId)
                    OR (
                        @HasCategories = 1
                        AND EXISTS (
                            SELECT 1
                            FROM [catalog].ProductCategories AS pc
                            WHERE pc.ProductId = p.Id AND pc.CategoryId IN @CategoryIds
                        )
                    )
                )
                AND (
                    @ApplyAudience = 0
                    OR (
                        (
                            NOT EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id AND par.Kind = N'CustomerCategory'
                            )
                            OR EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id
                                    AND par.Kind = N'CustomerCategory'
                                    AND par.AudienceId IN @CustomerCategoryIds
                            )
                        )
                        AND (
                            NOT EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id AND par.Kind = N'StoreCategory'
                            )
                            OR EXISTS (
                                SELECT 1
                                FROM [catalog].ProductAudienceRestrictions AS par
                                WHERE par.ProductId = p.Id
                                    AND par.Kind = N'StoreCategory'
                                    AND par.AudienceId IN @StoreCategoryIds
                            )
                        )
                    )
                )
            ORDER BY CASE WHEN p.BrandId = @BrandId THEN 0 ELSE 1 END, p.Name ASC, p.Id ASC
            OFFSET @Offset ROWS FETCH NEXT @CandidateLimit ROWS ONLY;
            """;

        DynamicParameters parameters = new(new
        {
            request.Id,
            source.BrandId,
            HasCategories = hasCategories ? 1 : 0,
            CategoryIds = hasCategories ? categoryIds : new[] { Guid.Empty },
            StoreProductIds = JsonSerializer.Serialize(storeProducts.ProductIds)
        });
        parameters.AddDynamicParams(CatalogStorefrontScope.AudienceParameters(storefront.Value));

        const int candidateBatchSize = 50;
        var substitutes = new List<ProductCardResponse>(limit);
        int offset = 0;
        while (substitutes.Count < limit)
        {
            parameters.Add("Offset", offset);
            parameters.Add("CandidateLimit", candidateBatchSize);
            List<ProductCardRow> rows =
                (await connection.QueryAsync<ProductCardRow>(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();
            if (rows.Count == 0)
            {
                break;
            }

            IReadOnlyList<ProductCardResponse> composed =
                await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken: cancellationToken);
            composed = await storefrontPricing.ApplyAsync(
                composed,
                storefront.Value,
                storeProducts,
                request.CustomerId,
                request.StoreId,
                vendorId: null,
                quantities: null,
                cancellationToken);

            IReadOnlyDictionary<Guid, bool> stock = await inventoryApi.GetPositiveStockMapAsync(
                request.StoreId,
                SelectedOfferAvailabilityScopes(composed, storeProducts),
                cancellationToken);
            ProductCardResponse[] available =
            [
                .. composed.Where(card => stock.TryGetValue(card.Id, out bool inStock) && inStock)
            ];
            if (available.Length > 0)
            {
                substitutes.AddRange(available.Select(card => card with { InStock = true }));
            }

            offset += rows.Count;
            if (rows.Count < candidateBatchSize)
            {
                break;
            }
        }

        return substitutes.Take(limit).ToArray();
    }

    private static InventoryBranchProductScope[] SelectedOfferAvailabilityScopes(
        IReadOnlyList<ProductCardResponse> cards,
        StoreProductScope storeProducts)
    {
        var selected = new List<(Guid BranchId, Guid ProductId)>(cards.Count);
        foreach (ProductCardResponse card in cards)
        {
            Guid branchId = card.ListedVendorBranchId
                ?? storeProducts.Branches
                    .Where(branch => branch.ProductIds.Contains(card.Id))
                    .Select(branch => branch.VendorBranchId)
                    .OrderBy(id => id)
                    .FirstOrDefault();
            if (branchId != Guid.Empty)
            {
                selected.Add((branchId, card.Id));
            }
        }

        return
        [
            .. selected
                .GroupBy(item => item.BranchId)
                .Select(group => new InventoryBranchProductScope(
                    group.Key,
                    [.. group.Select(item => item.ProductId).Distinct()]))
        ];
    }
}
