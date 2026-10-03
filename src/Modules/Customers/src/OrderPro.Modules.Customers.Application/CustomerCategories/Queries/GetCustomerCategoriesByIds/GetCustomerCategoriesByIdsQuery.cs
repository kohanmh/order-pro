using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;

public sealed record CategoryNameResponse(Guid Id, string Name);

public sealed record GetCustomerCategoriesByIdsQuery(IReadOnlyList<Guid> Ids)
    : IQuery<IReadOnlyList<CategoryNameResponse>>;
