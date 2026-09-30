using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

public sealed record GetAllStoreCategoriesQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor) : IQuery<StoreCategorySearchResponse>;
