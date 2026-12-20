using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.ValidateCampaignCategories;

internal sealed class ValidateCampaignCategoriesQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<ValidateCampaignCategoriesQuery, CampaignCategoryValidationResponse>
{
    public async Task<Result<CampaignCategoryValidationResponse>> Handle(
        ValidateCampaignCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

        Guid[] activeCustomers = customerIds.Length == 0
            ? []
            : (await repository.GetActiveCustomerCampaignCategoryIdsAsync(customerIds, cancellationToken)).ToArray();

        Guid[] existingStores = storeIds.Length == 0
            ? []
            : (await repository.GetExistingStoreCampaignCategoryIdsAsync(storeIds, cancellationToken)).ToArray();

        Guid[] invalidCustomers = customerIds.Except(activeCustomers).ToArray();
        Guid[] invalidStores = storeIds.Except(existingStores).ToArray();

        return new CampaignCategoryValidationResponse(
            invalidCustomers.Length == 0 && invalidStores.Length == 0,
            invalidCustomers,
            invalidStores);
    }
}
