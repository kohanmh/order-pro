using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;

internal sealed class GetStoreCategoriesQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<StoreCategoryResponse>>> Handle(
        GetStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {

        bool exists = await repository.StoreExistsForCategoriesAsync(request.StoreId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreCategoryResponse>>(StoreErrors.NotFound(request.StoreId));
        }

        IReadOnlyList<StoreCategoryResponse> items = await repository.GetAssignedStoreCategoriesAsync(request.StoreId, string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm.Trim(), cancellationToken);

        return Result.Success(items);
    }
}
