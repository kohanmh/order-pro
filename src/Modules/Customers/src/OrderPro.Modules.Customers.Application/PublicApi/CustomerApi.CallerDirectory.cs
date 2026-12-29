using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.ValidateCampaignCategories;
using OrderPro.Modules.Customers.Application.Customers.Queries.ResolveCampaignUsers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Application.PublicApi;

internal sealed partial class CustomerApi
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetScopedCustomerNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (caller?.Subject is not Guid subject || ids.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<CustomerNameResponse>> result = await ReadForCallerAsync(new GetCustomersByIdsQuery(NormalizeIds(ids)) { CallerId = subject }, cancellationToken);
        return result.IsSuccess ? result.Value.ToDictionary(item => item.Id, item => item.Name) : LogLookupFailure(nameof(GetScopedCustomerNamesAsync), result.Error);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetScopedStoreNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (caller?.Subject is not Guid subject || ids.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<StoreNameResponse>> result = await ReadForCallerAsync(new GetStoresByIdsQuery(NormalizeIds(ids)) { CallerId = subject }, cancellationToken);
        return result.IsSuccess ? result.Value.ToDictionary(item => item.Id, item => item.Name) : LogLookupFailure(nameof(GetScopedStoreNamesAsync), result.Error);
    }

    public async Task<bool> CanCurrentUserAccessStoreAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken = default)
    {
        if (caller?.Subject is not Guid subject || !caller.HasPermission(CustomerDirectoryPermissions.ProfileRead))
        {
            return false;
        }

        Result<IReadOnlyList<AccessibleStoreResponse>> result = await ReadForCallerAsync(new GetAccessibleStoresQuery(subject, customerId), cancellationToken);
        return result.IsSuccess && result.Value.Any(store => store.Id == storeId);
    }

    public async Task<Result<bool>> ValidateCampaignCategoriesAsync(IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default)
    {
        if (caller?.Subject is null)
        {
            return Result.Failure<bool>(StoreOrderableAccess.Denied);
        }

        Result<CampaignCategoryValidationResponse> result = await ReadForCallerAsync(new ValidateCampaignCategoriesQuery(customerCategoryIds, storeCategoryIds), cancellationToken);
        return result.IsSuccess ? Result.Success(result.Value.IsValid) : Result.Failure<bool>(result.Error);
    }

    public async Task<Result<IReadOnlyList<Guid>>> ResolveCampaignUsersAsync(IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default)
    {
        if (caller?.Subject is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(StoreOrderableAccess.Denied);
        }

        Result<IReadOnlyList<Guid>> result = await ReadForCallerAsync(new ResolveCampaignUsersQuery(customerCategoryIds, storeCategoryIds), cancellationToken);
        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetAuthorizedCustomerCategoryNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (caller?.HasPermission(CustomerDirectoryPermissions.MasterData) != true)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyDictionary<Guid, string>> result = await ReadForCallerAsync(
            async token => Result.Success(await GetCustomerCategoryNamesAsync(ids, token)), cancellationToken);
        return result.IsSuccess ? result.Value : new Dictionary<Guid, string>();
    }

    public async Task<DirectoryCustomer?> GetDirectoryCustomerAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (caller?.HasPermission(CustomerDirectoryPermissions.Read) != true)
        {
            return null;
        }

        Result<CustomerResponse> result = await ReadForCallerAsync(new GetCustomerQuery(id), cancellationToken);
        return result.IsSuccess && result.Value is { } item ? new DirectoryCustomer(item.Id, item.Code, item.Name, item.Phone, item.IsActive, item.CreatedAt) : null;
    }

    public async Task<DirectoryPage<DirectoryCustomer>> ListDirectoryCustomersAsync(int page, int pageSize, string searchTerm, CancellationToken cancellationToken = default)
    {
        if (caller?.HasPermission(CustomerDirectoryPermissions.Read) != true)
        {
            return new([], page, pageSize, 0);
        }

        Result<PaginatedResult<CustomerItemResponse>> result = await ReadForCallerAsync(new GetCustomersQuery(page, pageSize, searchTerm), cancellationToken);
        return result.IsSuccess
            ? new([.. result.Value.Items.Select(item => new DirectoryCustomer(item.Id, item.Code, item.Name, string.Empty, false, default))], result.Value.Page, result.Value.PageSize, result.Value.TotalCount)
            : new([], page, pageSize, 0);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetAuthorizedStoreCategoryNamesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (caller?.HasPermission(CustomerDirectoryPermissions.MasterData) != true)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyDictionary<Guid, string>> result = await ReadForCallerAsync(
            async token => Result.Success(await GetStoreCategoryNamesAsync(ids, token)), cancellationToken);
        return result.IsSuccess ? result.Value : new Dictionary<Guid, string>();
    }

    public async Task<DirectoryStore?> GetDirectoryStoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (caller?.HasPermission(CustomerDirectoryPermissions.Read) != true)
        {
            return null;
        }

        Result<StoreResponse> result = await ReadForCallerAsync(new GetStoreQuery(id), cancellationToken);
        return result.IsSuccess && result.Value is { } item ? new DirectoryStore(item.Id, item.Customer.Id, item.Name, item.Code, item.Phone, item.IsActive) : null;
    }

    public async Task<DirectoryPage<DirectoryStore>> ListDirectoryStoresAsync(int page, int pageSize, Guid? customerId, string searchTerm, CancellationToken cancellationToken = default)
    {
        if (caller?.HasPermission(CustomerDirectoryPermissions.Read) != true)
        {
            return new([], page, pageSize, 0);
        }

        Result<PaginatedResult<StoreItemResponse>> result = await ReadForCallerAsync(new GetStoresQuery(page, pageSize, customerId, searchTerm), cancellationToken);
        return result.IsSuccess
            ? new([.. result.Value.Items.Select(item => new DirectoryStore(item.Id, item.CustomerId, item.Name, item.Code, item.Phone, item.IsActive))], result.Value.Page, result.Value.PageSize, result.Value.TotalCount)
            : new([], page, pageSize, 0);
    }

    private Task<Result<T>> ReadForCallerAsync<T>(IQuery<T> query, CancellationToken cancellationToken) =>
        ReadForCallerAsync(token => sender.Send(query, token), cancellationToken);

    private async Task<Result<T>> ReadForCallerAsync<T>(Func<CancellationToken, Task<Result<T>>> read, CancellationToken cancellationToken)
    {
        try
        {
            return await read(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Customers directory read failed");
            return Result.Failure<T>(Error.Problem("Customers.DirectoryUnavailable", "The customer directory is unavailable."));
        }
    }
}
