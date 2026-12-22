namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;

public sealed record GetStoreCategoriesQuery(Guid StoreId)
    : IQuery<IReadOnlyList<StoreCategoryResponse>>;
