using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.ValidateCampaignCategories;

public sealed record ValidateCampaignCategoriesQuery(
    IReadOnlyList<Guid>? CustomerCategoryIds,
    IReadOnlyList<Guid>? StoreCategoryIds) : IQuery<CampaignCategoryValidationResponse>;

public sealed record CampaignCategoryValidationResponse(
    bool IsValid,
    IReadOnlyCollection<Guid> InvalidCustomerCategoryIds,
    IReadOnlyCollection<Guid> InvalidStoreCategoryIds);
