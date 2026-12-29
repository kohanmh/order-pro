using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed class GetCurrentStorefrontQueryHandler(
    IAccessQueryRepository repository,
    IStoreDelegationScope delegation,
    ICustomerQueryRepository customers,
    IStoreQueryRepository stores) : IQueryHandler<GetCurrentStorefrontQuery, CustomerStorefrontAudience>
{
    public async Task<Result<CustomerStorefrontAudience>> Handle(GetCurrentStorefrontQuery request, CancellationToken cancellationToken)
    {
        Result access = await StoreOrderableAccess.CanOrderAsync(
            repository, delegation, request.UserId, request.CustomerId, request.StoreId, false, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<CustomerStorefrontAudience>(access.Error);
        }

        IReadOnlyList<CustomerCategoryResponse> customerCategories =
            await customers.GetAssignedCustomerCategoriesAsync(request.CustomerId, null, cancellationToken);
        IReadOnlyList<StoreCategoryResponse> storeCategories =
            await stores.GetAssignedStoreCategoriesAsync(request.StoreId, null, cancellationToken);
        return new CustomerStorefrontAudience(request.CustomerId, request.StoreId,
            [.. customerCategories.Select(category => category.Id).Where(id => id != Guid.Empty).Distinct()],
            [.. storeCategories.Select(category => category.Id).Where(id => id != Guid.Empty).Distinct()]);
    }
}
