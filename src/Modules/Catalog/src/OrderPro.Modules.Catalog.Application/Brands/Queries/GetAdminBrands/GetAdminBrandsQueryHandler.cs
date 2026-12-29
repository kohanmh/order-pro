using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrands;

internal sealed class GetAdminBrandsQueryHandler(
    IBrandQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBrandsQuery, PaginatedResult<BrandAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<BrandAdminListItemResponse>>> Handle(
        GetAdminBrandsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        (int totalCount, List<BrandListRow> rows) = await repository.GetAdminBrandsAsync(term, normalized, page, pageSize, cancellationToken);

        List<BrandAdminListItemResponse> items =
        [
            .. rows.Select(x => new BrandAdminListItemResponse(
                x.Id,
                x.Name,
                x.Slug,
                x.LatinName,
                storage.ToPublicPath(x.ImagePath),
                x.Priority,
                x.IsActive,
                x.IsFavourite,
                Convert.ToBase64String(x.RowVersion)))
        ];

        return new PaginatedResult<BrandAdminListItemResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record BrandListRow(
        Guid Id,
        string Name,
        string Slug,
        string LatinName,
        string ImagePath,
        int Priority,
        bool IsActive,
        bool IsFavourite,
        byte[] RowVersion);
}
