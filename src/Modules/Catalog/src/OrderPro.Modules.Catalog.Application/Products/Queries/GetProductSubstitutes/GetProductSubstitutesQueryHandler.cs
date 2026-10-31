using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductSubstitutes;

internal sealed class GetProductSubstitutesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IAudienceCategoryLookupClient audienceLookup,
    IVendorListPriceClient vendorListPrices,
    IProductPricePreview pricePreview,
    IStorageProvider storage)
    : IQueryHandler<GetProductSubstitutesQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetProductSubstitutesQuery request,
        CancellationToken cancellationToken)
    {
        int limit = Math.Clamp(request.Limit, 1, 10);

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            audienceLookup,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(storefront.Error);
        }

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return Array.Empty<ProductCardResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<ProductCardRow> sourceRows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, [request.Id]);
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
        Guid[] categoryIds = (await connection.QueryAsync<Guid>(categorySql, new { request.Id })).AsList().ToArray();

        bool hasCategories = categoryIds.Length > 0;
        string sql =
            $"""
            SELECT
                {CatalogProductComposer.CardColumns}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1
                AND p.Id <> @Id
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
            ORDER BY CASE WHEN p.BrandId = @BrandId THEN 0 ELSE 1 END, p.Name ASC
            OFFSET 0 ROWS FETCH NEXT @Limit ROWS ONLY;
            """;

        DynamicParameters parameters = new(new
        {
            request.Id,
            source.BrandId,
            HasCategories = hasCategories ? 1 : 0,
            CategoryIds = hasCategories ? categoryIds : new[] { Guid.Empty },
            Limit = limit
        });
        parameters.AddDynamicParams(CatalogStorefrontScope.AudienceParameters(storefront.Value));

        List<ProductCardRow> rows = (await connection.QueryAsync<ProductCardRow>(sql, parameters)).AsList();
        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage);
        composed = await ProductCardVendorPrices.ApplyAsync(
            vendorListPrices,
            composed,
            vendorId: null,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        composed = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            composed,
            storefront.Value,
            request.CustomerId,
            vendorId: null,
            cancellationToken);
        return composed.ToArray();
    }
}
