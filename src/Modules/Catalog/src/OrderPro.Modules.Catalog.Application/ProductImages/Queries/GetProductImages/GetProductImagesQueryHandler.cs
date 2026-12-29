using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetProductImages;

internal sealed class GetProductImagesQueryHandler(
    IProductImageQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetProductImagesQuery, PaginatedResult<ProductImageAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductImageAdminResponse>>> Handle(
        GetProductImagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        bool exists = await repository.ProductExistsAsync(request.ProductId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<PaginatedResult<ProductImageAdminResponse>>(
                ProductErrors.NotFound(request.ProductId));
        }

        (int totalCount, IReadOnlyList<ProductImageAdminRow> rows) =
            await repository.GetProductImagesAsync(request.ProductId, term, page, pageSize, cancellationToken);

        var items = rows.Select(row => ProductImageAdminMapping.Map(row, storage)).ToList();

        return new PaginatedResult<ProductImageAdminResponse>(items, page, pageSize, totalCount);
    }
}
