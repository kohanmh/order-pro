using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

public sealed record GetAllStoreCategoriesQuery()
    : IQuery<IReadOnlyList<StoreCategoryLookupResponse>>;
