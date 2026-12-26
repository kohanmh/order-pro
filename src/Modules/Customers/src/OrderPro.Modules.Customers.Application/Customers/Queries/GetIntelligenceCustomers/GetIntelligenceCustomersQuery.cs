using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

public sealed record GetIntelligenceCustomersQuery(string SearchTerm = "") : IQuery<IReadOnlyList<IntelligenceCustomerResponse>>;

public sealed record GetIntelligenceCustomerQuery(Guid CustomerId) : IQuery<IntelligenceCustomerResponse>;

public sealed record IntelligenceCustomerResponse(Guid Id, string Code, string Name, bool IsActive, int StoreCount);
