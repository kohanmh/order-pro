using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.SearchStoreCategories;

public sealed record SearchStoreCategoriesQuery(
    string Term,
    int Limit = 20) : IQuery<IReadOnlyList<SearchStoreCategoryResponse>>;
