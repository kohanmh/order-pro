namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;

public sealed record CustomerCategoryLookupResponse(
    Guid Id,
    string Name);