namespace OrderPro.Modules.Finance.Application.Abstractions.Customers;

public interface ICustomerFinancialAccessClient
{
    Task<bool> CanAccessAsync(Guid customerId, string accessToken, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken = default);
}
