using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessFinancialScope;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;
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
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Stores.Checkout;
using DomainAccessRequestStatus = OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests.VendorBranchAccessRequestStatus;

namespace OrderPro.Modules.Customers.Application.PublicApi;

[ModulePublicApi(typeof(CustomerApi))]
[ModulePublicApi(typeof(ICustomerDirectoryApi), typeof(CustomerApi))]
[ModulePublicApi(typeof(ICustomerStoreAccessApi), typeof(CustomerApi))]
[ModulePublicApi(typeof(ICustomersImportApi), typeof(CustomerApi))]
[ModulePublicApi(typeof(ICustomerCheckoutApi), typeof(CustomerApi))]
internal sealed partial class CustomerApi(ISender sender, ILogger<CustomerApi> logger, IActiveStoreCheckoutLease checkoutLease, ICustomerCaller? caller = null)
    : ICustomerDirectoryApi, ICustomerStoreAccessApi, ICustomersImportApi, ICustomerCheckoutApi
{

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
        checkoutLease.ExecuteAsync(customerId, storeId, action, cancellationToken);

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
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken = default)
    {
        Result<VendorBranchAccessRequestStatus?> result = await LookupVendorBranchAccessRequestStatusAsync(
            storeId, customerId, vendorId, cancellationToken);
        return result.IsSuccess ? result.Value : throw new InvalidOperationException(result.Error.Code);
    }

    public async Task<Result<VendorBranchAccessRequestStatus?>> LookupVendorBranchAccessRequestStatusAsync(
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken = default)
    {
        Result<DomainAccessRequestStatus?> result = await sender.Send(
            new GetLatestVendorBranchAccessRequestStatusQuery(storeId, customerId, vendorId), cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<VendorBranchAccessRequestStatus?>(result.Error);
        }

        return MapStatus(result.Value);
    }

    internal static Result<VendorBranchAccessRequestStatus?> MapStatus(DomainAccessRequestStatus? status) => status switch
    {
        null => Result.Success<VendorBranchAccessRequestStatus?>(null),
        DomainAccessRequestStatus.Pending => Result.Success<VendorBranchAccessRequestStatus?>(VendorBranchAccessRequestStatus.Pending),
        DomainAccessRequestStatus.Approved => Result.Success<VendorBranchAccessRequestStatus?>(VendorBranchAccessRequestStatus.Approved),
        DomainAccessRequestStatus.Rejected => Result.Success<VendorBranchAccessRequestStatus?>(VendorBranchAccessRequestStatus.Rejected),
        DomainAccessRequestStatus.Cancelled => Result.Success<VendorBranchAccessRequestStatus?>(VendorBranchAccessRequestStatus.Cancelled),
        _ => Result.Failure<VendorBranchAccessRequestStatus?>(
            Error.Problem("Customers.UnknownVendorBranchAccessRequestStatus", "The request status is unavailable."))
    };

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
        Guid storeId, CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await LookupStoreVendorBranchIdsAsync(storeId, cancellationToken);
        return result.IsSuccess ? result.Value : [];
    }

    public Task<Result<IReadOnlyList<Guid>>> LookupStoreVendorBranchIdsAsync(
        Guid storeId, CancellationToken cancellationToken = default) =>
        sender.Send(new GetStoreVendorBranchIdsQuery(storeId), cancellationToken);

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
        Guid? customerId, Guid? storeId, Guid userId = default, CancellationToken cancellationToken = default)
    {
        Result<bool> result = await sender.Send(new EnsureCurrentPricingScopeQuery(userId, customerId, storeId), cancellationToken);
        return result.IsSuccess
            ? Result.Success()
            : Result.Failure(Error.Problem("Customers.InvalidPricingScope", "The requested customer or store scope is unavailable."));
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
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default)
    {
        Result<bool> result = await CheckStoreAccessAsync(userId, customerId, storeId, cancellationToken);
        return result.IsSuccess && result.Value;
    }

    public Task<Result<bool>> CheckStoreAccessAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
        sender.Send(new CheckStoreAccessQuery(userId, customerId, storeId), cancellationToken);

    public Task<Result<bool>> ValidateActiveResourceScopeAsync(
        Guid customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
        sender.Send(new ValidateActiveResourceScopeQuery(customerId, storeId), cancellationToken);

    public async Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default)
    {
        Result<CustomerStorefrontAudience> result = await GetStorefrontAudienceForUserAsync(
            userId, customerId, storeId, cancellationToken);
        if (result.IsSuccess)
        {
            return new CustomerStorefrontAudienceLookup(CustomerStorefrontAudienceStatus.Accessible, result.Value);
        }

        CustomerStorefrontAudienceStatus status = result.Error.Code switch
        {
            "Customers.NotFound" => CustomerStorefrontAudienceStatus.CustomerNotFound,
            "Customers.StoreAccessDenied" or "Stores.NotFound" => CustomerStorefrontAudienceStatus.StoreNotAllowed,
            _ => CustomerStorefrontAudienceStatus.Unavailable
        };
        return new CustomerStorefrontAudienceLookup(status, null);
    }

    public Task<Result<CustomerStorefrontAudience>> GetStorefrontAudienceForUserAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
        sender.Send(new GetCurrentStorefrontQuery(userId, customerId, storeId), cancellationToken);

    public Task<Result<CustomerDiscountCategories>> GetDiscountCategoriesAsync(
        Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
        sender.Send(new GetDiscountCategoriesQuery(userId, customerId, storeId), cancellationToken);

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
        IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyDictionary<Guid, string>> result = await LookupCustomerNamesAsync(customerIds, cancellationToken);
        return result.IsSuccess ? result.Value : LogLookupFailure(nameof(GetCustomerNamesAsync), result.Error);
    }

    public async Task<Result<IReadOnlyDictionary<Guid, string>>> LookupCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<CustomerNameResponse>> result = await sender.Send(new GetCustomersByIdsQuery(customerIds), cancellationToken);
        return result.IsSuccess
            ? Result.Success<IReadOnlyDictionary<Guid, string>>(result.Value.ToDictionary(item => item.Id, item => item.Name))
            : Result.Failure<IReadOnlyDictionary<Guid, string>>(result.Error);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyDictionary<Guid, string>> result = await LookupStoreNamesAsync(storeIds, cancellationToken);
        return result.IsSuccess ? result.Value : LogLookupFailure(nameof(GetStoreNamesAsync), result.Error);
    }

    public async Task<Result<IReadOnlyDictionary<Guid, string>>> LookupStoreNamesAsync(
        IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<StoreNameResponse>> result = await sender.Send(new GetStoresByIdsQuery(storeIds), cancellationToken);
        return result.IsSuccess
            ? Result.Success<IReadOnlyDictionary<Guid, string>>(result.Value.ToDictionary(item => item.Id, item => item.Name))
            : Result.Failure<IReadOnlyDictionary<Guid, string>>(result.Error);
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

    private IReadOnlyList<Guid> LogLookupIdsFailure(string operation, Error error)
    {
        LogLookupFailure(operation, error);
        return [];
    }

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

    public async Task<ImportCustomersResponse> ImportCustomersAsync(
        ImportCustomersRequest request, CancellationToken cancellationToken = default)
    {
        Result<ImportCustomersResponse> result = await ApplyCustomersImportAsync(request, cancellationToken);
        return result.IsSuccess ? result.Value : new ImportCustomersResponse(
            [.. request.Items.Select(item => new ImportCustomersCustomerItemResult(item.Id, false, result.Error.Code))]);
    }

    public async Task<Result<ImportCustomersResponse>> ApplyCustomersImportAsync(
        ImportCustomersRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCustomersResponse([]);
        }

        var command = new ImportCustomersCommand(
            [.. request.Items.Select(item => new ImportCustomerItem(
                Id: item.Id,
                Action: item.Action switch
                {
                    CustomerImportActions.Upsert => ImportCustomerActions.Upsert,
                    CustomerImportActions.Update => ImportCustomerActions.Update,
                    CustomerImportActions.Archive => ImportCustomerActions.Archive,
                    _ => int.MinValue
                },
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
            return Result.Failure<ImportCustomersResponse>(result.Error);
        }

        return new ImportCustomersResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersCustomerItemResult(item.Id, item.Succeeded, item.ErrorCode))]);
    }

    public async Task<ImportStoresResponse> ImportStoresAsync(
        ImportStoresRequest request, CancellationToken cancellationToken = default)
    {
        Result<ImportStoresResponse> result = await ApplyStoresImportAsync(request, cancellationToken);
        return result.IsSuccess ? result.Value : new ImportStoresResponse(
            [.. request.Items.Select(item => new ImportCustomersStoreItemResult(item.Id, false, result.Error.Code))]);
    }

    public async Task<Result<ImportStoresResponse>> ApplyStoresImportAsync(
        ImportStoresRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportStoresResponse([]);
        }

        var command = new ImportStoresCommand(
            [.. request.Items.Select(item => new ImportStoreItem(
                Id: item.Id,
                Action: item.Action switch
                {
                    StoreImportActions.Upsert => ImportStoreActions.Upsert,
                    StoreImportActions.Update => ImportStoreActions.Update,
                    StoreImportActions.Archive => ImportStoreActions.Archive,
                    _ => int.MinValue
                },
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
            return Result.Failure<ImportStoresResponse>(result.Error);
        }

        return new ImportStoresResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersStoreItemResult(item.Id, item.Succeeded, item.ErrorCode))]);
    }

    public async Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(
        ImportStoreVendorBranchesRequest request, CancellationToken cancellationToken = default)
    {
        Result<ImportStoreVendorBranchesResponse> result = await ApplyStoreVendorBranchesImportAsync(request, cancellationToken);
        return result.IsSuccess ? result.Value : new ImportStoreVendorBranchesResponse(
            [.. request.Items.Select(item => new ImportCustomersStoreVendorBranchItemResult(item.Id, false, result.Error.Code))]);
    }

    public async Task<Result<ImportStoreVendorBranchesResponse>> ApplyStoreVendorBranchesImportAsync(
        ImportStoreVendorBranchesRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportStoreVendorBranchesResponse([]);
        }

        var command = new ImportStoreVendorBranchesCommand(
            [.. request.Items.Select(item => new ImportStoreVendorBranchItem(
                Id: item.Id,
                Action: item.Action switch
                {
                    StoreVendorBranchImportActions.Upsert => ImportStoreVendorBranchActions.Upsert,
                    StoreVendorBranchImportActions.Update => ImportStoreVendorBranchActions.Update,
                    StoreVendorBranchImportActions.Archive => ImportStoreVendorBranchActions.Archive,
                    _ => int.MinValue
                },
                IdempotencyKey: item.IdempotencyKey,
                StoreId: item.StoreId,
                VendorId: item.VendorId,
                VendorBranchId: item.VendorBranchId))]);

        Result<ImportStoreVendorBranchesResult> result = await sender.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<ImportStoreVendorBranchesResponse>(result.Error);
        }

        return new ImportStoreVendorBranchesResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersStoreVendorBranchItemResult(item.Id, item.Succeeded, item.ErrorCode))]);
    }

    public async Task<Result<CustomerCheckoutSnapshot>> GetCheckoutSnapshotAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default)
    {
        Result<DiscountAudienceResponse> result = await sender.Send(
            new GetDiscountAudienceQuery(userId, customerId, storeId) { PreserveAccessError = true }, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<CustomerCheckoutSnapshot>(result.Error);
        }

        DiscountAudienceResponse audience = result.Value;
        return new CustomerCheckoutSnapshot(
            audience.CustomerId, storeId, audience.AllowedPaymentMethodIds, audience.AllowedDeliveryMethodIds,
            audience.DeliveryAddressSnapshot, audience.RecipientName, audience.RecipientPhone, audience.CustomerName,
            audience.StoreName, audience.CustomerNationalCode, audience.CustomerEconomicCode,
            audience.CustomerAddress, audience.CustomerPostalCode, audience.StoreAddress);
    }

    public async Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated = false,
        CancellationToken cancellationToken = default)
    {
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
        return lookup;
    }
}
