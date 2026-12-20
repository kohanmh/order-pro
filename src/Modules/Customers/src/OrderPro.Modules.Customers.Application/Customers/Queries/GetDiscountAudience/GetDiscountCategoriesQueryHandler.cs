using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed class GetDiscountCategoriesQueryHandler(IAccessQueryRepository repository, IStoreDelegationScope delegation)
    : IQueryHandler<GetDiscountCategoriesQuery, CustomerDiscountCategories>
{
    public async Task<Result<CustomerDiscountCategories>> Handle(GetDiscountCategoriesQuery request, CancellationToken cancellationToken)
    {
        Result access = await StoreOrderableAccess.CanOrderAsync(
            repository, delegation, request.UserId, request.CustomerId, request.StoreId, false, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<CustomerDiscountCategories>(access.Error);
        }

        IReadOnlyList<Guid> customerCategories = await repository.GetDiscountCustomerCategoryIdsAsync(request.CustomerId, cancellationToken);
        IReadOnlyList<Guid> storeCategories = request.StoreId is { } storeId
            ? await repository.GetDiscountStoreCategoryIdsAsync(storeId, cancellationToken)
            : [];
        return new CustomerDiscountCategories(customerCategories, storeCategories);
    }
}
