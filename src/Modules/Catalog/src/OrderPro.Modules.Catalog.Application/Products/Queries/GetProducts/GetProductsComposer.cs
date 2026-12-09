using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal static class GetProductsComposer
{
    public static async Task<IReadOnlyList<GetProductsRow>> LoadActiveByIdsAsync(
        DbConnection connection,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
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
                p.[UpdatedAtUtc] AS {nameof(GetProductsRow.UpdatedAtUtc)},
                p.[VendorID] AS {nameof(GetProductsRow.VendorId)}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND p.Id IN @Ids
            """;

        return (await connection.QueryAsync<GetProductsRow>(new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();
    }

    public static async Task<IReadOnlyList<ProductCardResponse>> ComposeAsync(
        DbConnection connection,
        Guid userId,
        IReadOnlyList<GetProductsRow> rows,
        IStorageProvider storage,
        CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(x => x.Id)];
        Guid[] brandIds = [.. rows.Where(x => x.BrandId.HasValue).Select(x => x.BrandId!.Value).Distinct()];

        const string sql =
            """
            SELECT [Id], [Name], [Slug], [LatinName], [ImagePath], [Priority], [IsActive], [IsFavourite]
            FROM [catalog].Brands
            WHERE @HasBrands = 1 AND Id IN @BrandIds;

            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @ProductIds;

            SELECT Id, Name, Slug, ParentId, ImagePath, SortOrder, TaxRateId, IsActive
            FROM [catalog].Categories;

            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1;

            SELECT [Id], [ProductId], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] IN @ProductIds AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC;

            SELECT ProductId
            FROM [catalog].WishlistItems
            WHERE @HasUser = 1 AND UserId = @UserId AND ProductId IN @ProductIds;
            """;

        using SqlMapper.GridReader results = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new
            {
                HasBrands = brandIds.Length > 0 ? 1 : 0,
                BrandIds = brandIds.Length > 0 ? brandIds : [Guid.Empty],
                ProductIds = ids,
                HasUser = userId != Guid.Empty ? 1 : 0,
                UserId = userId
            }, cancellationToken: cancellationToken));

        var brands = (await results.ReadAsync<BrandCardRow>())
            .ToDictionary(x => x.Id);
        List<ProductCategoryRow> links = (await results.ReadAsync<ProductCategoryRow>()).AsList();
        List<CategoryCardRow> allCategories = (await results.ReadAsync<CategoryCardRow>()).AsList();
        var taxMap = (await results.ReadAsync<TaxRateCandidate>())
            .ToDictionary(x => x.Id);
        List<ImageCardRow> images = (await results.ReadAsync<ImageCardRow>()).AsList();
        var wished = (await results.ReadAsync<Guid>()).ToHashSet();

        var categoryMap = allCategories.ToDictionary(x => x.Id);
        var taxCategories = allCategories.ToDictionary(
            x => x.Id,
            x => new TaxCategoryNode(x.Id, x.Name, x.ParentId, x.TaxRateId, x.IsActive));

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
            int packSize = Math.Max(1, row.PackSize);
            int firstValid = Product.FirstPackMultiple(row.MinOrderQuantity, packSize);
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
                OwnerVendorId = row.VendorId,
                Name = row.Name,
                Brand = brand,
                Categories = [],
                Images = images.Where(x => x.ProductId == row.Id).Select(x => new ProductCardImageResponse(
                    x.Id, storage.ToPublicPath(x.ImagePath), x.AltText, x.IsPrimary)).ToArray(),
                Unit = row.Unit,
                DisplayUnit = ProductUnitDisplay.ToFa(row.Unit),
                MinOrderQuantity = row.MinOrderQuantity,
                MaxOrderQuantity = row.MaxOrderQuantity,
                PackSize = packSize,
                PiecesPerCarton = row.PiecesPerCarton,
                FirstValidOrderQuantity = firstValid,
                Price = prices.Price,
                CatalogPrice = row.BasePrice,
                BasePrice = prices.BasePrice,
                DiscountPrice = prices.DiscountPrice,
                FinalPrice = prices.FinalPrice,
                PackPrice = prices.BasePrice * packSize,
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
    DateTime UpdatedAtUtc,
    Guid? VendorId);
