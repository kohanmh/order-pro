namespace OrderPro.Modules.Customers.PublicApi;

public sealed record DirectoryCustomer(Guid Id, string Code, string Name, string Phone, bool IsActive, DateTime CreatedAt);
