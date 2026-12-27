using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.BuildingBlocks.Application.Pagination;


namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

internal sealed class SearchProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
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

        IEnumerable<ProductRow> rows = await connection.QueryAsync<ProductRow>(
            new CommandDefinition(
                SearchProductsImage.SearchSql,
                new
                {
                    Search = normalizedSearch.Length == 0 ? null : normalizedSearch,
                    VendorId = vendorFilter,
                    BrandId = request.BrandId is { } brandId && brandId != Guid.Empty ? brandId : (Guid?)null,
                    CategoryId = request.CategoryId is { } categoryId && categoryId != Guid.Empty ? categoryId : (Guid?)null,
                    CreatedAt = request.All ? null : cursor?.CreatedAt,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1,
                    CategoryRestricted = allowedCategories is null ? 0 : 1,
                    CategoryIds = categoryIds.Length == 0 ? [Guid.Empty] : categoryIds,
                    VisitorRestricted = request.VisitorProductIds is null ? 0 : 1,
                    VisitorProductIds = request.VisitorProductIds?.ToArray() ?? [Guid.Empty]
                },
                cancellationToken: cancellationToken));

        var products = rows.ToList();

        if (request.All)
        {
            return Result.Success(
                new SearchProductsResponse(products.Select(Map).ToList(), null, false));
        }

        bool hasNextPage = products.Count > limit;

        if (hasNextPage)
        {
            products.RemoveAt(products.Count - 1);
        }

        ProductRow? lastProduct = products.LastOrDefault();

        string? nextCursor = hasNextPage && lastProduct is not null
            ? new ProductSearchCursor(
                lastProduct.CreatedAtUtc,
                lastProduct.Id)
                .Encode()
            : null;

        return Result.Success(
            new SearchProductsResponse(
                products.Select(Map).ToList(),
                nextCursor,
                hasNextPage));
    }

    private ProductResponse Map(ProductRow product) =>
        new(
            product.Id,
            product.Name,
            product.Sku ?? string.Empty,
            product.Barcode ?? string.Empty,
            product.VendorId,
            product.VendorName ?? string.Empty,
            SearchProductsImage.ToPublicPath(storage, product.ImagePath),
            product.BrandId,
            product.BrandName ?? string.Empty,
            product.PiecesPerCarton);

    private sealed record ProductRow(
        Guid Id,
        string Name,
        string? Sku,
        string? Barcode,
        Guid? VendorId,
        string? VendorName,
        Guid? BrandId,
        string? BrandName,
        int PiecesPerCarton,
        DateTime CreatedAtUtc,
        string? ImagePath);
}
