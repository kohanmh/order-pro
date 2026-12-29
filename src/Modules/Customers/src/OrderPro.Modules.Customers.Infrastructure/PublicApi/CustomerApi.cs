using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessFinancialScope;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomerIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStoreIds;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetStoreCategoriesByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAssignedVendorIdsForStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchMappings;
using OrderPro.Modules.Customers.Application.Stores.Queries.IsVendorAssignedToStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.IsActiveStoreForCustomer;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Customers.Infrastructure.Stores;
using DomainAccessRequestStatus = OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests.VendorBranchAccessRequestStatus;

namespace OrderPro.Modules.Customers.Infrastructure.PublicApi;

internal sealed class CustomerApi(ISender sender, ILogger<CustomerApi> logger, IConfiguration configuration) : ICustomerApi
{
    private readonly Dictionary<(Guid UserId, Guid CustomerId, Guid StoreId), CustomerStorefrontAudienceLookup> storefrontCache = [];
    private readonly Dictionary<Guid, IReadOnlyList<Guid>> branchIdsCache = [];
    private readonly Dictionary<(Guid UserId, Guid CustomerId, Guid? StoreId, bool Delegated), CustomerDiscountAudienceLookup> discountAudienceCache = [];

    public Task<Result> EnsureRegisteredCustomerAsync(
        Guid userId,
        string firstName,
        string lastName,
        string mobile,
        string nationalCode,
        CancellationToken cancellationToken = default) =>
        sender.Send(
            new CreateRegisteredCustomerCommand(userId, firstName, lastName, mobile, nationalCode),
            cancellationToken);

    public async Task<bool> CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default)
    {
        Result<bool> result = await sender.Send(new CanAccessStoreOrderHistoryQuery(userId, customerId, storeId), cancellationToken);
        return result.IsSuccess && result.Value;
    }

    public Task<Result<T>> WithActiveStoreAsync<T>(
        Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action, CancellationToken cancellationToken = default) =>
        CheckoutStoreLease.ExecuteAsync(configuration.GetConnectionString("WriteDatabase")!,
            customerId, storeId, action, cancellationToken);

    public async Task<bool> IsVendorAssignedToStoreAsync(
        Guid storeId,
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        Result<bool> result = await sender.Send(
            new IsVendorAssignedToStoreQuery(storeId, vendorId), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Code);
        }

        return result.Value;
    }

    public async Task<VendorBranchAccessRequestStatus?> GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        Result<DomainAccessRequestStatus?> result = await sender.Send(
            new GetLatestVendorBranchAccessRequestStatusQuery(storeId, customerId, vendorId), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Code);
        }

        return (VendorBranchAccessRequestStatus?)result.Value;
    }

    public async Task<IReadOnlyList<Guid>> FindNearbyActiveStoreIdsAsync(
        Guid originStoreId,
        double radiusKilometers,
        int maxCandidates,
        CancellationToken cancellationToken = default)
    {
        if (originStoreId == Guid.Empty || radiusKilometers <= 0 || maxCandidates <= 0)
        {
            return [];
        }

        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new FindNearbyActiveStoreIdsQuery(originStoreId, radiusKilometers, maxCandidates),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi FindNearbyActiveStoreIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return result.Value;
    }

    public async Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return [];
        }

        if (branchIdsCache.TryGetValue(storeId, out IReadOnlyList<Guid>? cachedBranches))
        {
            return cachedBranches;
        }

        Result<IReadOnlyList<Guid>> result =
            await sender.Send(new GetStoreVendorBranchIdsQuery(storeId), cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetStoreVendorBranchIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        branchIdsCache[storeId] = result.Value;
        return result.Value;
    }

    public async Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>([]);
        }

        Result<IReadOnlyList<StoreVendorBranchMappingResponse>> result =
            await sender.Send(new GetStoreVendorBranchMappingsQuery(storeId), cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetStoreVendorBranchesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<IReadOnlyList<CustomerStoreVendorBranch>>(result.Error);
        }

        return Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
        [
            .. result.Value.Select(row => new CustomerStoreVendorBranch(row.VendorBranchId, row.VendorId))
        ]);
    }

    public async Task<Result<IReadOnlyList<Guid>>> GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.InvalidPricingScope", "Customer and store are required."));
        }

        Result<OrderableBranchesResponse> result = await sender.Send(
            new GetOrderableBranchesQuery(userId, customerId, storeId, delegated),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetOrderableVendorBranchIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<IReadOnlyList<Guid>>(result.Error);
        }

        return Result.Success<IReadOnlyList<Guid>>(
            [.. result.Value.VendorBranchIds.Where(id => id != Guid.Empty).Distinct()]);
    }

    public async Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                Error.Problem("Customers.InvalidPricingScope", "Customer and store are required."));
        }

        Result<OrderableBranchesResponse> result = await sender.Send(
            new GetOrderableBranchesQuery(userId, customerId, storeId, delegated),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetOrderableBranchesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(result.Error);
        }

        if (result.Value.Branches is { Count: > 0 } items
            && items.All(item => item.VendorBranchId != Guid.Empty && item.VendorId != Guid.Empty))
        {
            return Result.Success<IReadOnlyList<CustomerOrderableBranch>>(
            [
                .. items
                    .Select(item => new CustomerOrderableBranch(item.VendorBranchId, item.VendorId))
                    .GroupBy(item => item.VendorBranchId)
                    .Select(group => group.First())
            ]);
        }

        // A payload without the vendor per branch cannot prove the owner scope.
        return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
            Error.Problem(
                "Customers.OrderableBranchVendorMappingMissing",
                "Orderable branches are missing vendor mapping."));
    }

    public async Task<Result> EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId = default,
        CancellationToken cancellationToken = default)
    {
        if (customerId is null)
        {
            return storeId is null
                ? Result.Success()
                : Result.Failure(Error.Problem("Customers.InvalidPricingScope", "Store requires a customer."));
        }

        if (customerId.Value == Guid.Empty)
        {
            return Result.Failure(Error.Problem("Customers.InvalidPricingScope", "Customer is required."));
        }

        if (storeId is null)
        {
            IReadOnlyDictionary<Guid, string> names =
                await GetCustomerNamesAsync([customerId.Value], cancellationToken);
            return names.ContainsKey(customerId.Value)
                ? Result.Success()
                : Result.Failure(Error.Problem("Customers.InvalidPricingScope", "Customer was not found."));
        }

        if (storeId.Value == Guid.Empty)
        {
            return Result.Failure(Error.Problem("Customers.InvalidPricingScope", "Store is required."));
        }

        bool accessible = await IsStoreAccessibleAsync(
            userId,
            customerId.Value,
            storeId.Value,
            cancellationToken);

        return accessible
            ? Result.Success()
            : Result.Failure(Error.Problem("Customers.InvalidPricingScope", "Store is not accessible."));
    }

    public async Task<IReadOnlyList<Guid>> GetAssignedVendorIdsForStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<Guid>> result =
            await sender.Send(new GetAssignedVendorIdsForStoreQuery(storeId), cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetAssignedVendorIdsForStoreAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return result.Value;
    }

    public async Task<Result<IReadOnlyList<Guid>>> LookupAssignedVendorIdsForStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyList<Guid>> result =
            await sender.Send(new GetAssignedVendorIdsForStoreQuery(storeId), cancellationToken);
        if (result.IsFailure && logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "CustomerApi LookupAssignedVendorIdsForStoreAsync failed: {ErrorCode} - {ErrorMessage}",
                result.Error.Code,
                result.Error.Description);
        }

        return result;
    }

    public async Task<bool> IsStoreAccessibleAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return false;
        }

        if (userId == Guid.Empty)
        {
            Result<bool> ownership = await sender.Send(
                new IsActiveStoreForCustomerQuery(customerId, storeId),
                cancellationToken);
            if (ownership.IsFailure)
            {
                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError(
                        "CustomerApi IsStoreAccessibleAsync failed: {ErrorCode} - {ErrorMessage}",
                        ownership.Error.Code,
                        ownership.Error.Description);
                }

                return false;
            }

            return ownership.Value;
        }

        Result<IReadOnlyList<AccessibleStoreResponse>> accessible = await sender.Send(
            new GetAccessibleStoresQuery(userId, customerId),
            cancellationToken);
        if (accessible.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi IsStoreAccessibleAsync failed: {ErrorCode} - {ErrorMessage}",
                    accessible.Error.Code,
                    accessible.Error.Description);
            }

            return false;
        }

        return accessible.Value.Any(store => store.Id == storeId);
    }

    public async Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.StoreNotAllowed,
                null);
        }

        if (storefrontCache.TryGetValue((userId, customerId, storeId), out CustomerStorefrontAudienceLookup? cachedLookup))
        {
            return cachedLookup;
        }

        if (userId == Guid.Empty)
        {
            Result<bool> ownership = await sender.Send(
                new IsActiveStoreForCustomerQuery(customerId, storeId),
                cancellationToken);
            if (ownership.IsFailure)
            {
                LogStorefrontFailure(ownership.Error);
                return new CustomerStorefrontAudienceLookup(
                    CustomerStorefrontAudienceStatus.Unavailable,
                    null);
            }

            if (!ownership.Value)
            {
                return new CustomerStorefrontAudienceLookup(
                    CustomerStorefrontAudienceStatus.StoreNotAllowed,
                    null);
            }
        }
        else
        {
            Result<IReadOnlyList<AccessibleStoreResponse>> accessible = await sender.Send(
                new GetAccessibleStoresQuery(userId, customerId),
                cancellationToken);
            if (accessible.IsFailure)
            {
                LogStorefrontFailure(accessible.Error);
                CustomerStorefrontAudienceStatus status = accessible.Error.Code == "Customers.NotFound"
                    ? CustomerStorefrontAudienceStatus.CustomerNotFound
                    : CustomerStorefrontAudienceStatus.Unavailable;
                return new CustomerStorefrontAudienceLookup(status, null);
            }

            if (!accessible.Value.Any(store => store.Id == storeId))
            {
                return new CustomerStorefrontAudienceLookup(
                    CustomerStorefrontAudienceStatus.StoreNotAllowed,
                    null);
            }
        }

        Task<Result<IReadOnlyList<CustomerCategoryResponse>>> customerCategoriesTask = sender.Send(
            new GetCustomerCategoriesQuery(customerId),
            cancellationToken);
        Task<Result<IReadOnlyList<StoreCategoryResponse>>> storeCategoriesTask = sender.Send(
            new GetStoreCategoriesQuery(storeId),
            cancellationToken);

        await Task.WhenAll(customerCategoriesTask, storeCategoriesTask);

        Result<IReadOnlyList<CustomerCategoryResponse>> customerCategories = await customerCategoriesTask;
        Result<IReadOnlyList<StoreCategoryResponse>> storeCategories = await storeCategoriesTask;
        if (customerCategories.IsFailure || storeCategories.IsFailure)
        {
            LogStorefrontFailure(customerCategories.IsFailure
                ? customerCategories.Error
                : storeCategories.Error);
            return new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.Unavailable,
                null);
        }

        CustomerStorefrontAudienceLookup resolved = new(
            CustomerStorefrontAudienceStatus.Accessible,
            new CustomerStorefrontAudience(
                customerId,
                storeId,
                [.. customerCategories.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()],
                [.. storeCategories.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()]));
        storefrontCache[(userId, customerId, storeId)] = resolved;
        return resolved;
    }

    public async Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<CustomerCategoryResponse>> result = await sender.Send(
            new GetCustomerCategoriesQuery(customerId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetAssignedCustomerCategoryIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return [.. result.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()];
    }

    public async Task<Result<IReadOnlyList<Guid>>> LookupAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyList<CustomerCategoryResponse>> result = await sender.Send(
            new GetCustomerCategoriesQuery(customerId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi LookupAssignedCustomerCategoryIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<IReadOnlyList<Guid>>(result.Error);
        }

        return Result.Success<IReadOnlyList<Guid>>(
            [.. result.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()]);
    }

    public async Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<StoreCategoryResponse>> result = await sender.Send(
            new GetStoreCategoriesQuery(storeId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetAssignedStoreCategoryIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return [.. result.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()];
    }

    public async Task<Result<IReadOnlyList<Guid>>> LookupAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyList<StoreCategoryResponse>> result = await sender.Send(
            new GetStoreCategoriesQuery(storeId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi LookupAssignedStoreCategoryIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Result.Failure<IReadOnlyList<Guid>>(result.Error);
        }

        return Result.Success<IReadOnlyList<Guid>>(
            [.. result.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()]);
    }

    public async Task<bool> CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty)
        {
            return false;
        }

        Result<bool> result = await sender.Send(
            new CanAccessFinancialScopeQuery(userId, customerId),
            cancellationToken);

        return result.IsSuccess && result.Value;
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = NormalizeIds(customerIds);
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<CustomerNameResponse>> result = await sender.Send(
            new GetCustomersByIdsQuery(ids),
            cancellationToken);

        return result.IsSuccess
            ? result.Value.ToDictionary(item => item.Id, item => item.Name)
            : LogLookupFailure("GetCustomerNamesAsync", result.Error);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = NormalizeIds(storeIds);
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<StoreNameResponse>> result = await sender.Send(
            new GetStoresByIdsQuery(ids),
            cancellationToken);

        return result.IsSuccess
            ? result.Value.ToDictionary(item => item.Id, item => item.Name)
            : LogLookupFailure("GetStoreNamesAsync", result.Error);
    }

    public async Task<IReadOnlyList<Guid>> SearchCustomerIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new SearchCustomerIdsQuery(searchTerm),
            cancellationToken);

        return result.IsSuccess
            ? result.Value
            : LogLookupIdsFailure("SearchCustomerIdsAsync", result.Error);
    }

    public async Task<IReadOnlyList<Guid>> SearchStoreIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new SearchStoreIdsQuery(searchTerm),
            cancellationToken);

        return result.IsSuccess
            ? result.Value
            : LogLookupIdsFailure("SearchStoreIdsAsync", result.Error);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = NormalizeIds(customerCategoryIds);
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<CategoryNameResponse>> result = await sender.Send(
            new GetCustomerCategoriesByIdsQuery(ids),
            cancellationToken);

        return result.IsSuccess
            ? result.Value.ToDictionary(item => item.Id, item => item.Name)
            : LogLookupFailure("GetCustomerCategoryNamesAsync", result.Error);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = NormalizeIds(storeCategoryIds);
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<CategoryNameResponse>> result = await sender.Send(
            new GetStoreCategoriesByIdsQuery(ids),
            cancellationToken);

        return result.IsSuccess
            ? result.Value.ToDictionary(item => item.Id, item => item.Name)
            : LogLookupFailure("GetStoreCategoryNamesAsync", result.Error);
    }

    private static Guid[] NormalizeIds(IReadOnlyList<Guid> ids) =>
        [.. ids.Where(id => id != Guid.Empty).Distinct()];

    private Dictionary<Guid, string> LogLookupFailure(string operation, Error error)
    {
        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "CustomerApi {Operation} failed: {ErrorCode} - {ErrorMessage}",
                operation,
                error.Code,
                error.Description);
        }

        return new Dictionary<Guid, string>();
    }

    private IReadOnlyList<Guid> LogLookupIdsFailure(string operation, Error error)
    {
        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "CustomerApi {Operation} failed: {ErrorCode} - {ErrorMessage}",
                operation,
                error.Code,
                error.Description);
        }

        return [];
    }

    private void LogStorefrontFailure(Error error)
    {
        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "CustomerApi GetStorefrontAudienceAsync failed: {ErrorCode} - {ErrorMessage}",
                error.Code,
                error.Description);
        }
    }

    public async Task<ImportCustomersResponse> ImportCustomersAsync(
        ImportCustomersRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCustomersResponse([]);
        }

        var command = new ImportCustomersCommand(
            [.. request.Items.Select(item => new ImportCustomerItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                Code: item.Code,
                Name: item.Name,
                FirstName: item.FirstName,
                LastName: item.LastName,
                NationalCode: item.NationalCode,
                EconomicCode: item.EconomicCode,
                RegistrationNumber: item.RegistrationNumber,
                Phone: item.Phone,
                Address: item.Address,
                PostalCode: item.PostalCode,
                CreditLimit: item.CreditLimit,
                IsActive: item.IsActive,
                IsDeleted: item.IsDeleted,
                DeletedByUserId: item.DeletedByUserId,
                DeleteReason: item.DeleteReason,
                OutSourceID: item.OutSourceID,
                OutSourceStatusID: item.OutSourceStatusID,
                OutSourceCompanyID: item.OutSourceCompanyID))]);

        Result<ImportCustomersResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi ImportCustomersAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportCustomersResponse(
                [.. request.Items.Select(item => new ImportCustomersCustomerItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportCustomersResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersCustomerItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<ImportStoresResponse> ImportStoresAsync(
        ImportStoresRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportStoresResponse([]);
        }

        var command = new ImportStoresCommand(
            [.. request.Items.Select(item => new ImportStoreItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                CustomerId: item.CustomerId,
                Name: item.Name,
                Code: item.Code,
                Phone: item.Phone,
                Fax: item.Fax,
                Address: item.Address,
                PostalCode: item.PostalCode,
                Latitude: item.Latitude,
                Longitude: item.Longitude,
                CityId: item.CityId,
                TagCode: item.TagCode,
                NfcTagGuid: item.NfcTagGuid,
                VisitQrCode: item.VisitQrCode,
                Description: item.Description,
                DiscountPercent: item.DiscountPercent,
                IsActive: item.IsActive))]);

        Result<ImportStoresResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi ImportStoresAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportStoresResponse(
                [.. request.Items.Select(item => new ImportCustomersStoreItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportStoresResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersStoreItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(
        ImportStoreVendorBranchesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportStoreVendorBranchesResponse([]);
        }

        var command = new ImportStoreVendorBranchesCommand(
            [.. request.Items.Select(item => new ImportStoreVendorBranchItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                StoreId: item.StoreId,
                VendorId: item.VendorId,
                VendorBranchId: item.VendorBranchId))]);

        Result<ImportStoreVendorBranchesResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi ImportStoreVendorBranchesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportStoreVendorBranchesResponse(
                [.. request.Items.Select(item => new ImportCustomersStoreVendorBranchItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportStoreVendorBranchesResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersStoreVendorBranchItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default)
    {
        (Guid UserId, Guid CustomerId, Guid? StoreId, bool Delegated) cacheKey = (userId, customerId, storeId, delegated);
        if (discountAudienceCache.TryGetValue(cacheKey, out CustomerDiscountAudienceLookup? cached)
            && cached.Succeeded)
        {
            return cached;
        }

        Result<DiscountAudienceResponse> result = await sender.Send(
            new GetDiscountAudienceQuery(userId, customerId, storeId, delegated),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetDiscountAudienceAsync failed: {ErrorCode}",
                    result.Error.Code);
            }

            return new CustomerDiscountAudienceLookup(false, null);
        }

        DiscountAudienceResponse value = result.Value;
        var lookup = new CustomerDiscountAudienceLookup(
            true,
            new CustomerDiscountAudience(
                value.CustomerId,
                value.StoreId,
                value.CustomerCategoryIds,
                value.StoreCategoryIds,
                value.AllowedPaymentMethodIds,
                value.AllowedDeliveryMethodIds,
                value.DeliveryAddressSnapshot,
                value.RecipientName,
                value.RecipientPhone,
                value.CustomerName,
                value.StoreName,
                value.CustomerNationalCode,
                value.CustomerEconomicCode,
                value.CustomerAddress,
                value.CustomerPostalCode,
                value.StoreAddress));
        discountAudienceCache[cacheKey] = lookup;
        return lookup;
    }
}
