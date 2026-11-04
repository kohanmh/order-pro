using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;

public sealed record GetCustomer360Query(Guid UserId) : IQuery<Customer360>;
