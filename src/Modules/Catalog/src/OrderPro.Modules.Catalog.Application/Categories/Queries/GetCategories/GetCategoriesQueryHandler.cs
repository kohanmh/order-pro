using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;

internal sealed class GetCategoriesQueryHandler(
    ICategoryQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetCategoriesQuery, PaginatedResult<CategoryItemResponse>>
{
    public async Task<Result<PaginatedResult<CategoryItemResponse>>> Handle(
        GetCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        (int totalCount, List<CategoryRow> rows) = await repository.GetCategoriesAsync(term, normalized, page, pageSize, cancellationToken);
        
        var items = rows.Select(x => new CategoryItemResponse(
            x.Id,
            x.Name,
            x.Slug,
            x.ParentId,
            storage.ToPublicPath(x.ImagePath),
            x.IsActive,
            Convert.ToBase64String(x.RowVersion))).ToList();

        return new PaginatedResult<CategoryItemResponse>(items, page, pageSize, totalCount);
    }


    internal sealed record CategoryRow(
        Guid Id,
        string Name,
        string Slug,
        Guid? ParentId,
        string ImagePath,
        Guid? TaxRateId,
        bool IsActive,
        byte[] RowVersion);

    private sealed record RestrictionRow(Guid CategoryId, string Kind, Guid MethodId);
}
