using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Customers;

public interface ICustomersClient
{
    Task<Result> ValidateCampaignCategoriesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Guid>>> ResolveUserIdsAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default);
}

public sealed record CampaignCategoryValidationResponse(
    bool IsValid,
    IReadOnlyCollection<Guid> InvalidCustomerCategoryIds,
    IReadOnlyCollection<Guid> InvalidStoreCategoryIds);
