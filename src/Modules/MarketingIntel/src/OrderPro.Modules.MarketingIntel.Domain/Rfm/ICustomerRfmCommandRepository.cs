using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Rfm;

public interface ICustomerRfmCommandRepository : IGenericCommandRepository<CustomerRfm, Guid>
{
    Task ReplaceAsync(IReadOnlyList<CustomerRfm> rows, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerRfm>> ListRfmAsync(CancellationToken cancellationToken);
}
