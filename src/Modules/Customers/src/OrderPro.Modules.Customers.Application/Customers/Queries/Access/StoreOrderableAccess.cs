using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal static class StoreOrderableAccess
{
    internal static readonly Error Denied = Error.Forbidden("Customers.StoreAccessDenied", "Access to the customer or store was denied.");

    public static async Task<Result> CanOrderAsync(
        IAccessQueryRepository repository,
        IStoreDelegationScope delegation,
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return Result.Failure(Denied);
        }

        Result<Guid?> scope = await ResolveScopeAsync(delegation, userId, customerId, storeId, delegated, cancellationToken);
        if (scope.IsFailure || (scope.Value.HasValue && !storeId.HasValue))
        {
            return Result.Failure(scope.IsFailure ? scope.Error : Denied);
        }

        CustomerAccessState? customer = await repository.GetCurrentCustomerAccessAsync(userId, customerId, cancellationToken);
        Result membership = CheckCustomer(customer, customerId, scope.Value.HasValue);
        if (membership.IsFailure || !storeId.HasValue)
        {
            return membership;
        }

        StoreAccessState? store = (await repository.GetCurrentStoresAsync(userId, customerId, storeId, cancellationToken))
            .SingleOrDefault();
        if (store is null)
        {
            return Result.Failure(StoreErrors.NotFound(storeId.Value));
        }

        return CanUseStore(customer!, store, customerId, scope.Value)
            ? Result.Success()
            : Result.Failure(Denied);
    }

    public static async Task<Result<IReadOnlyList<AccessibleStoreResponse>>> ListAsync(
        IAccessQueryRepository repository,
        IStoreDelegationScope delegation,
        GetAccessibleStoresQuery request,
        CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty || request.CustomerId == Guid.Empty || request.DelegatedStoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<AccessibleStoreResponse>>(Denied);
        }

        Result<Guid?> scope = await ResolveScopeAsync(
            delegation, request.UserId, request.CustomerId, request.DelegatedStoreId,
            request.DelegatedStoreId.HasValue, cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AccessibleStoreResponse>>(scope.Error);
        }

        CustomerAccessState? customer = await repository.GetCurrentCustomerAccessAsync(
            request.UserId, request.CustomerId, cancellationToken);
        Result membership = CheckCustomer(customer, request.CustomerId, scope.Value.HasValue);
        if (membership.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AccessibleStoreResponse>>(membership.Error);
        }

        IReadOnlyList<StoreAccessState> stores = await repository.GetCurrentStoresAsync(
            request.UserId, request.CustomerId, scope.Value, cancellationToken);
        string term = request.SearchTerm?.Trim() ?? string.Empty;
        return Result.Success<IReadOnlyList<AccessibleStoreResponse>>(
            [.. stores.Where(store => CanUseStore(customer!, store, request.CustomerId, scope.Value))
                .Where(store => term.Length == 0
                    || store.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || store.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || store.Code.Contains(term, StringComparison.OrdinalIgnoreCase))
                .Select(store => new AccessibleStoreResponse(store.Id, store.Name, store.Code))]);
    }

    private static Result CheckCustomer(CustomerAccessState? customer, Guid customerId, bool delegated)
    {
        if (customer is null || customer.IsDeleted)
        {
            return Result.Failure(CustomerErrors.NotFound(customerId));
        }

        return customer.IsActive && (customer.IsMember || delegated)
            ? Result.Success()
            : Result.Failure(Denied);
    }

    private static bool CanUseStore(CustomerAccessState customer, StoreAccessState store, Guid customerId, Guid? scopedStoreId) =>
        AssistantScopePolicy.CanAccess(
            authenticated: true, customer.IsActive, customer.IsMember || scopedStoreId == store.Id,
            store.IsActive, store.CustomerId == customerId,
            customer.HasStoreGrants, store.IsAssigned);

    private static async Task<Result<Guid?>> ResolveScopeAsync(
        IStoreDelegationScope delegation, Guid userId, Guid customerId, Guid? storeId, bool requested,
        CancellationToken cancellationToken)
    {
        Result<VisitorStoreSession?> scope = await delegation.GetAsync(cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<Guid?>(scope.Error);
        }

        if (scope.Value is not { } visitor)
        {
            return requested ? Result.Failure<Guid?>(Denied) : Result.Success<Guid?>(null);
        }

        return visitor.SubjectId == userId && visitor.CustomerId == customerId
            && (!storeId.HasValue || storeId == visitor.StoreId)
            ? Result.Success<Guid?>(visitor.StoreId)
            : Result.Failure<Guid?>(Denied);
    }
}
