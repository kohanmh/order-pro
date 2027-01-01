using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

public interface ICustomerEventCommandRepository : IGenericCommandRepository<CustomerEvent, Guid>
{
    Task<CustomerEvent?> FindEventByKeyAsync(string eventKey, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerEvent>> ListEventsAsync(int take, CancellationToken cancellationToken);
}
