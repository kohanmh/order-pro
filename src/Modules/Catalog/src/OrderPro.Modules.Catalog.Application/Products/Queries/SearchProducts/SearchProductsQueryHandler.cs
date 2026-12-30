using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.BuildingBlocks.Application.Pagination;


namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

internal sealed class SearchProductsQueryHandler(
    IProductLookupQueryRepository repository,
    IProductCardQueryRepository productCards,
    IPricingQueryApi pricingApi,
    IUserProductAccess productAccess,
    IStorageProvider storage)
    : IQueryHandler<SearchProductsQuery, SearchProductsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchProductsResponse>> Handle(
        SearchProductsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = ProductSearchCursor.Decode(request.Cursor);

        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchProductsResponse>(
                ProductErrors.InvalidCursor);
        }

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            productCards,
            request.UserId,
            cancellationToken);
        HashSet<Guid>? allowedCategories = allowed.IsFailure ? [] : allowed.Value;
        Guid[] categoryIds = allowedCategories is null ? [] : [.. allowedCategories];
        if (allowedCategories is not null && categoryIds.Length == 0)
        {
            return Result.Success(new SearchProductsResponse([], null, false));
        }

        Guid? vendorFilter = request.VendorId is { } vendorId && vendorId != Guid.Empty
            ? vendorId
            : null;

        var filter = new ProductSearchFilter(
            Search: normalizedSearch.Length == 0 ? null : normalizedSearch,
            VendorId: vendorFilter,
            BrandId: request.BrandId is { } brandId && brandId != Guid.Empty ? brandId : null,
            CategoryId: request.CategoryId is { } categoryId && categoryId != Guid.Empty ? categoryId : null,
            CreatedAt: request.All ? null : cursor?.CreatedAt,
            Id: request.All ? null : cursor?.Id,
            Take: request.All ? MaxLimit : limit + 1,
            CategoryRestricted: allowedCategories is null ? 0 : 1,
            CategoryIds: categoryIds.Length == 0 ? [Guid.Empty] : categoryIds,
            VisitorRestricted: request.VisitorProductIds is null ? 0 : 1,
            VisitorProductIds: request.VisitorProductIds?.ToArray() ?? [Guid.Empty]);

        var products = (await repository.SearchAsync(filter, cancellationToken)).ToList();

        bool hasNextPage = !request.All && products.Count > limit;

        if (hasNextPage)
        {
            products.RemoveAt(products.Count - 1);
        }

        ProductSearchRow? lastProduct = products.LastOrDefault();

        string? nextCursor = hasNextPage && lastProduct is not null
            ? new ProductSearchCursor(
                lastProduct.CreatedAtUtc,
                lastProduct.Id)
                .Encode()
            : null;

        Result<IReadOnlyDictionary<Guid, string>> names = await ProductVendorNames.LoadAsync(
            pricingApi, products.Select(product => product.VendorId), cancellationToken);
        if (names.IsFailure)
        {
            return Result.Failure<SearchProductsResponse>(names.Error);
        }

        return Result.Success(
            new SearchProductsResponse(
                products.Select(product => Map(product, ProductVendorNames.Find(names.Value, product.VendorId))).ToList(),
                nextCursor,
                hasNextPage));
    }

    private ProductResponse Map(ProductSearchRow product, string vendorName) =>
        new(
            product.Id,
            product.Name,
            product.Sku ?? string.Empty,
            product.Barcode ?? string.Empty,
            product.VendorId,
            vendorName,
            SearchProductsImage.ToPublicPath(storage, product.ImagePath),
            product.BrandId,
            product.BrandName ?? string.Empty,
            product.PiecesPerCarton);
}
