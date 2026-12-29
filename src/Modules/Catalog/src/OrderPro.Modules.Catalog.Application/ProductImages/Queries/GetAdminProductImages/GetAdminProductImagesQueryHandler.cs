using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

internal sealed class GetAdminProductImagesQueryHandler(
    IProductImageQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetAdminProductImagesQuery, PaginatedResult<ProductImageAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductImageAdminResponse>>> Handle(
        GetAdminProductImagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, List<ProductImageAdminRow> rows) = await repository.GetAdminProductImagesAsync(term, page, pageSize, cancellationToken);
        var items = rows.Select(row => ProductImageAdminMapping.Map(row, storage)).ToList();

        return new PaginatedResult<ProductImageAdminResponse>(items, page, pageSize, totalCount);
    }
}
