using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;

namespace OrderPro.Modules.Engagement.Infrastructure.Customers;

internal sealed class CustomersDirectoryClient(ICustomerDirectoryApi directory) : ICustomersClient
{
    public async Task<Result> ValidateCampaignCategoriesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (customerCategoryIds.Count == 0 && storeCategoryIds.Count == 0)
        {
            return Result.Success();
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure(EngagementErrors.AccessTokenRequired);
        }

        Result<bool> result = await directory.ValidateCampaignCategoriesAsync(customerCategoryIds, storeCategoryIds, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure(MapError(result.Error));
        }

        return result.Value ? Result.Success() : Result.Failure(CampaignErrors.CategoryValidationFailed);
    }

    public async Task<Result<IReadOnlyList<Guid>>> ResolveUserIdsAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (customerCategoryIds.Count == 0 && storeCategoryIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.AccessTokenRequired);
        }

        Result<IReadOnlyList<Guid>> result = await directory.ResolveCampaignUsersAsync(customerCategoryIds, storeCategoryIds, cancellationToken);
        return result.IsSuccess ? result : Result.Failure<IReadOnlyList<Guid>>(MapError(result.Error));
    }

    private static Error MapError(Error error) => error.Type is ErrorType.Forbidden or ErrorType.Unauthorized
        ? EngagementErrors.AccessTokenRequired : EngagementErrors.CustomersUnavailable;

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, string accessToken, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(accessToken)
            ? Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>())
            : directory.GetScopedCustomerNamesAsync(customerIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, string accessToken, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(accessToken)
            ? Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>())
            : directory.GetAuthorizedCustomerCategoryNamesAsync(customerCategoryIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, string accessToken, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(accessToken)
            ? Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>())
            : directory.GetAuthorizedStoreCategoryNamesAsync(storeCategoryIds, cancellationToken);
}
