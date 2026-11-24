using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal static class GetProductsComposer
{
    public static async Task<IReadOnlyList<GetProductsRow>> LoadActiveByIdsAsync(
        DbConnection connection,
        IReadOnlyCollection<Guid> ids)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        string sql =
            $"""
            SELECT
                p.[Id] AS {nameof(GetProductsRow.Id)},
                p.[Name] AS {nameof(GetProductsRow.Name)},
                p.[BrandId] AS {nameof(GetProductsRow.BrandId)},
                p.[TaxRateId] AS {nameof(GetProductsRow.TaxRateId)},
                p.[Unit] AS {nameof(GetProductsRow.Unit)},
                p.[MinOrderQuantity] AS {nameof(GetProductsRow.MinOrderQuantity)},
                p.[MaxOrderQuantity] AS {nameof(GetProductsRow.MaxOrderQuantity)},
                p.[PackSize] AS {nameof(GetProductsRow.PackSize)},
                p.[PiecesPerCarton] AS {nameof(GetProductsRow.PiecesPerCarton)},
                p.[BasePrice] AS {nameof(GetProductsRow.BasePrice)},
                p.[IsActive] AS {nameof(GetProductsRow.IsActive)},
                p.[IsFeatured] AS {nameof(GetProductsRow.IsFeatured)},
                p.[SortOrder] AS {nameof(GetProductsRow.SortOrder)},
                p.[UpdatedAtUtc] AS {nameof(GetProductsRow.UpdatedAtUtc)}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND p.Id IN @Ids
            """;

        return (await connection.QueryAsync<GetProductsRow>(sql, new { Ids = ids })).AsList();
    }

    public static async Task<IReadOnlyList<ProductCardResponse>> ComposeAsync(
        DbConnection connection,
        Guid userId,
        IReadOnlyList<GetProductsRow> rows,
        IStorageProvider storage)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(x => x.Id)];
        Guid[] brandIds = [.. rows.Where(x => x.BrandId.HasValue).Select(x => x.BrandId!.Value).Distinct()];

        Dictionary<Guid, BrandCardRow> brands = [];
        if (brandIds.Length > 0)
        {
            const string brandSql =
                """
                SELECT [Id], [Name], [Slug], [LatinName], [ImagePath], [Priority], [IsActive], [IsFavourite]
                FROM [catalog].Brands
                WHERE Id IN @Ids
                """;
            IEnumerable<BrandCardRow> brandRows =
                await connection.QueryAsync<BrandCardRow>(brandSql, new { Ids = brandIds });
            brands = brandRows.ToDictionary(x => x.Id);
        }

        const string linkSql =
            """
            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @Ids
            """;
        List<ProductCategoryRow> links =
            (await connection.QueryAsync<ProductCategoryRow>(linkSql, new { Ids = ids })).AsList();

        const string categorySql =
            """
            SELECT Id, Name, Slug, ParentId, ImagePath, SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories
            """;
        List<CategoryCardRow> allCategories =
            (await connection.QueryAsync<CategoryCardRow>(categorySql)).AsList();
        var categoryMap = allCategories.ToDictionary(x => x.Id);
        var taxCategories = allCategories.ToDictionary(
            x => x.Id,
            x => new TaxCategoryNode(x.Id, x.Name, x.ParentId, x.TaxRateId, x.IsActive));

        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1
            """;
        var taxMap = (await connection.QueryAsync<TaxRateCandidate>(taxSql)).ToDictionary(x => x.Id);

        const string imageSql =
            """
            SELECT [Id], [ProductId], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] IN @Ids AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC
            """;
        List<ImageCardRow> images =
            (await connection.QueryAsync<ImageCardRow>(imageSql, new { Ids = ids })).AsList();

        HashSet<Guid> wished = [];
        if (userId != Guid.Empty)
        {
            const string wishSql =
                """
                SELECT ProductId
                FROM [catalog].WishlistItems
                WHERE UserId = @UserId AND ProductId IN @Ids
                """;
            IEnumerable<Guid> wishRows =
                await connection.QueryAsync<Guid>(wishSql, new { UserId = userId, Ids = ids });
            wished = wishRows.ToHashSet();
        }

        return rows.Select(row =>
        {
            Guid[] assignedCategoryIds =
            [
                .. links
                    .Where(x =>
                        x.ProductId == row.Id
                        && categoryMap.TryGetValue(x.CategoryId, out CategoryCardRow? category)
                        && category.IsActive)
                    .Select(x => x.CategoryId)
            ];

            decimal taxPercent = TaxPolicy.Resolve(
                row.TaxRateId,
                assignedCategoryIds,
                taxCategories,
                taxMap)?.Rate.Percent ?? 0m;
            int firstValid = Product.FirstPackMultiple(row.MinOrderQuantity, row.PackSize);
            ProductDisplayPrices prices = ProductDisplayPricing.Compute(row.BasePrice, taxPercent, 0m);

            BrandCardResponse? brand = null;
            if (row.BrandId.HasValue && brands.TryGetValue(row.BrandId.Value, out BrandCardRow? brandRow))
            {
                brand = new BrandCardResponse(
                    brandRow.Id,
                    brandRow.Name,
                    brandRow.Slug,
                    brandRow.LatinName,
                    storage.ToPublicPath(brandRow.ImagePath),
                    brandRow.Priority,
                    brandRow.IsActive,
                    brandRow.IsFavourite);
            }

            return new ProductCardResponse
            {
                Id = row.Id,
                Name = row.Name,
                Brand = brand,
                Categories = [],
                Images = images.Where(x => x.ProductId == row.Id).Select(x => new ProductCardImageResponse(
                    x.Id, storage.ToPublicPath(x.ImagePath), x.AltText, x.IsPrimary)).ToArray(),
                Unit = row.Unit,
                DisplayUnit = ProductUnitDisplay.ToFa(row.Unit),
                MinOrderQuantity = row.MinOrderQuantity,
                MaxOrderQuantity = row.MaxOrderQuantity,
                PackSize = row.PackSize,
                PiecesPerCarton = row.PiecesPerCarton,
                FirstValidOrderQuantity = firstValid,
                Price = prices.Price,
                CatalogPrice = row.BasePrice,
                BasePrice = prices.BasePrice,
                DiscountPrice = prices.DiscountPrice,
                FinalPrice = prices.FinalPrice,
                PackPrice = prices.BasePrice * row.PackSize,
                TaxPercent = taxPercent,
                DiscountPercent = 0m,
                IsActive = row.IsActive,
                IsFeatured = row.IsFeatured,
                IsWishlisted = wished.Contains(row.Id)
            };
        }).ToArray();
    }
}

internal sealed record GetProductsRow(
    Guid Id,
    string Name,
    Guid? BrandId,
    Guid? TaxRateId,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal BasePrice,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    DateTime UpdatedAtUtc);
