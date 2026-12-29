namespace OrderPro.Modules.Customers.PublicApi;

public sealed record DirectoryStore(Guid Id, Guid CustomerId, string Name, string Code, string Phone, bool IsActive);
