using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;

internal sealed class GetAllCategoriesQueryHandler(
    ICategoryQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetAllCategoriesQuery, IReadOnlyList<AllCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<AllCategoryResponse>>> Handle(
        GetAllCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        List<AllCategoryResponse> items = await repository.GetAllCategoriesAsync(request.ParentId, search, cancellationToken);

        return items
            .Select(x => x with { ImagePath = string.IsNullOrWhiteSpace(x.ImagePath) ? null : storage.ToPublicPath(x.ImagePath) })
            .ToList();
    }
}
