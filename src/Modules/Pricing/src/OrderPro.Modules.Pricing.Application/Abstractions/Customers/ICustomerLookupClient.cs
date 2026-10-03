namespace OrderPro.Modules.Pricing.Application.Abstractions.Customers;

public interface ICustomerLookupClient
{
    Task<IReadOnlyList<NamedLookupDto>> GetCustomersAsync(
        IReadOnlyCollection<Guid> customerIds,
        CancellationToken cancellationToken = default);
}

public interface IStoreLookupClient
{
    Task<IReadOnlyList<NamedLookupDto>> GetStoresAsync(
        IReadOnlyCollection<Guid> storeIds,
        CancellationToken cancellationToken = default);
}

public sealed record NamedLookupDto(Guid Id, string Name);
