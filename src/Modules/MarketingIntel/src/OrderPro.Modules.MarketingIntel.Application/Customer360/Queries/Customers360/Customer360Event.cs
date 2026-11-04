namespace OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;

public sealed record Customer360Event(Guid Id, string Name, Guid? CustomerId, Guid? UserId, DateTime OccurredAtUtc);
