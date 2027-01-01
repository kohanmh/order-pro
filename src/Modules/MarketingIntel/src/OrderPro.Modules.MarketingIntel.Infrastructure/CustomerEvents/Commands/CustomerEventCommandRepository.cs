using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.CustomerEvents.Commands;

internal sealed class CustomerEventCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<CustomerEvent, Guid, MarketingIntelDbContext>(context), ICustomerEventCommandRepository
{
    public Task<CustomerEvent?> FindEventByKeyAsync(string eventKey, CancellationToken cancellationToken) =>
        FirstRelatedAsync<CustomerEvent>(item => item.EventKey == eventKey, cancellationToken);

    public async Task<IReadOnlyList<CustomerEvent>> ListEventsAsync(int take, CancellationToken cancellationToken) =>
        await LoadDescendingAsync(item => item.OccurredAtUtc, take < 1 ? 50 : Math.Min(take, 200), cancellationToken);
}
