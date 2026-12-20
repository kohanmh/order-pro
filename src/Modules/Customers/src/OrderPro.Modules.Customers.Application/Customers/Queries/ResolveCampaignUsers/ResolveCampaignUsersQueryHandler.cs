using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.ResolveCampaignUsers;

internal sealed class ResolveCampaignUsersQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<ResolveCampaignUsersQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        ResolveCampaignUsersQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] customerCategories = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategories = IdentifierNormalizer.Normalize(request.StoreCategoryIds);
        var users = new HashSet<Guid>();
        if (customerCategories.Length > 0)
        {
            foreach (Guid userId in await repository.GetCustomerCampaignUsersAsync(customerCategories, cancellationToken))
            {
                users.Add(userId);
            }
        }

        if (storeCategories.Length > 0)
        {
            foreach (Guid userId in await repository.GetStoreCampaignUsersAsync(storeCategories, cancellationToken))
            {
                users.Add(userId);
            }
        }

        return users.ToArray();
    }
}
