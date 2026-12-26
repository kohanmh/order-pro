using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;

public sealed record GetAllCustomerCategoriesQuery(
    bool OnlyActive = true,
    string SearchTerm = "")
    : IQuery<IReadOnlyList<CustomerCategoryLookupResponse>>;