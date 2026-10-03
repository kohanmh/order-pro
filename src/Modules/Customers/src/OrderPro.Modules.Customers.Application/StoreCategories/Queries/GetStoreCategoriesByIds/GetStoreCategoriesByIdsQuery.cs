using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetStoreCategoriesByIds;

public sealed record GetStoreCategoriesByIdsQuery(IReadOnlyList<Guid> Ids)
    : IQuery<IReadOnlyList<CategoryNameResponse>>;
