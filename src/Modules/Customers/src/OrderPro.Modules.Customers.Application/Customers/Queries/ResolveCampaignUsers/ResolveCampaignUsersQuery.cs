using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.ResolveCampaignUsers;

public sealed record ResolveCampaignUsersQuery(
    IReadOnlyList<Guid>? CustomerCategoryIds,
    IReadOnlyList<Guid>? StoreCategoryIds) : IQuery<IReadOnlyList<Guid>>;
