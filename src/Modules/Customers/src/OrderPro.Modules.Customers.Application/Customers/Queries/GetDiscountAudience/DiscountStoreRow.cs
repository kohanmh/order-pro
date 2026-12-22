namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed record DiscountStoreRow(Guid Id, Guid CustomerId, string Name, bool IsActive, string Phone, string Address);
