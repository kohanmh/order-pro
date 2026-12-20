using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed class ValidateActiveResourceScopeQueryHandler(IAccessQueryRepository repository)
    : IQueryHandler<ValidateActiveResourceScopeQuery, bool>
{
    public async Task<Result<bool>> Handle(ValidateActiveResourceScopeQuery request, CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<bool>(Error.Problem("Customers.InvalidStoreScope", "Valid resource identifiers are required."));
        }

        CustomerAccessState? customer = await repository.GetCurrentCustomerAccessAsync(null, request.CustomerId, cancellationToken);
        if (customer is null || customer.IsDeleted)
        {
            return Result.Failure<bool>(CustomerErrors.NotFound(request.CustomerId));
        }

        if (request.StoreId is not Guid storeId)
        {
            return Result.Success(customer.IsActive);
        }

        StoreAccessState? store = (await repository.GetCurrentStoresAsync(null, request.CustomerId, storeId, cancellationToken))
            .SingleOrDefault();
        if (store is null)
        {
            return Result.Failure<bool>(StoreErrors.NotFound(storeId));
        }

        return Result.Success(customer.IsActive && store.IsActive && store.CustomerId == request.CustomerId);
    }
}
