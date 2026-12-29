using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal static class GetProductsComposer
{
    public static async Task<IReadOnlyList<ProductCardResponse>> ComposeAsync(
        IProductListingQueryRepository repository,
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

        (Dictionary<Guid, BrandCardRow> brands, IReadOnlyList<ProductCategoryRow> links,
            IReadOnlyList<CategoryCardRow> allCategories, Dictionary<Guid, TaxRateCandidate> taxMap,
            IReadOnlyList<ImageCardRow> images, HashSet<Guid> wished) =
            await repository.LoadListingCardsAsync(userId, ids, brandIds, cancellationToken);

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
