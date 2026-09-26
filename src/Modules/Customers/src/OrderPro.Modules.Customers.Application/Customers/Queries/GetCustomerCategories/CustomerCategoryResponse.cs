namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;

public sealed record CustomerCategoryResponse(
    Guid Id,
    string Name,
    string Color);
