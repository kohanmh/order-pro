using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Customers;

public interface ICustomerStoreAccess
{
    Task<Result> EnsureAccessibleAsync(
        Guid customerId,
        Guid storeId,
        string bearer,
        CancellationToken cancellationToken);
}
