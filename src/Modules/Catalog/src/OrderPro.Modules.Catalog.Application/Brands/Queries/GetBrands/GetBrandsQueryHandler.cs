using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetBrands;

internal sealed class GetBrandsQueryHandler(
    IBrandQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetBrandsQuery, PaginatedResult<BrandItemResponse>>
{
    public async Task<Result<PaginatedResult<BrandItemResponse>>> Handle(
        GetBrandsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        (int totalCount, List<BrandRow> rows) = await repository.GetBrandsAsync(term, normalized, page, pageSize, cancellationToken);

        var items = rows.Select(x => new BrandItemResponse(
            x.Id,
            x.Name,
            x.Slug,
            x.LatinName,
            storage.ToPublicPath(x.ImagePath),
            x.IsFavourite)).ToList();

        return new PaginatedResult<BrandItemResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record BrandRow(
        Guid Id,
        string Name,
        string Slug,
        string LatinName,
        string ImagePath,
        bool IsFavourite);
}
