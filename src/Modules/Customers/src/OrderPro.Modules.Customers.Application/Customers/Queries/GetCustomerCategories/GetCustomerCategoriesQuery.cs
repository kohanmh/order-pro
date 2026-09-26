using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;

public sealed record GetCustomerCategoriesQuery(Guid CustomerId)
    : IQuery<IReadOnlyList<CustomerCategoryResponse>>;
