namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

public sealed record CustomerItemResponse(
    Guid Id,
    string Code,
    string Name,
    string NationalCode,
    IReadOnlyList<CustomerListCategoryResponse> Categories);

public sealed record CustomerListCategoryResponse(Guid Id, string Name, string Color);
