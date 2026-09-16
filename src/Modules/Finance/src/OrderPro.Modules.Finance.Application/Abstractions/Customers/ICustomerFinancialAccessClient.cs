namespace OrderPro.Modules.Finance.Application.Abstractions.Customers;

public interface ICustomerFinancialAccessClient
{
    Task<bool> CanAccessAsync(Guid customerId, string accessToken, CancellationToken cancellationToken = default);
}
