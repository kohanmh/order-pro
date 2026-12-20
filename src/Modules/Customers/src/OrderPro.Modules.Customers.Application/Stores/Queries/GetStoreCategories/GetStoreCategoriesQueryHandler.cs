using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;

internal sealed class GetStoreCategoriesQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<StoreCategoryResponse>>> Handle(
        GetStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {

        int exists = await repository.StoreExistsForCategoriesAsync(request.StoreId, cancellationToken);
        if (exists == 0)
        {
            return Result.Failure<IReadOnlyList<StoreCategoryResponse>>(StoreErrors.NotFound(request.StoreId));
        }

        IReadOnlyList<StoreCategoryResponse> items = await repository.GetAssignedStoreCategoriesAsync(request.StoreId, cancellationToken);

        return Result.Success(items);
    }
}
