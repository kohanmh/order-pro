using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;

public sealed record GetStoreCategoriesQuery(Guid StoreId, string SearchTerm = "")
    : IQuery<IReadOnlyList<StoreCategoryResponse>>;
