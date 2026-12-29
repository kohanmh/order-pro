namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

public sealed record GetIntelligenceCustomersQuery(string SearchTerm = "") : IQuery<IReadOnlyList<IntelligenceCustomerResponse>>
{
    public Guid? CallerId { get; init; }
}

public sealed record GetIntelligenceCustomerQuery(Guid CustomerId) : IQuery<IntelligenceCustomerResponse>
{
    public Guid? CallerId { get; init; }
}

public sealed record IntelligenceCustomerResponse(Guid Id, string Code, string Name, bool IsActive, int StoreCount);
