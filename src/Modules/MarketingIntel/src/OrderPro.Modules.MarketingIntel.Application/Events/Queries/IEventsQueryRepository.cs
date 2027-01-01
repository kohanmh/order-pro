using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries.GetEvent;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;
using OrderPro.Modules.MarketingIntel.Application.Events.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries;

public interface IEventsQueryRepository : IQueryRepository
{
    Task<GetEventRow?> GetEventAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ListEventsRow>> ListEventsAsync(string? search, string? eventType, int take, bool hasUserMatch, bool hasCustomerMatch, bool hasStoreMatch, bool hasTypeMatch, bool hasSourceMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, string[] matchedTypes, string[] matchedSources, CancellationToken cancellationToken);

    Task<IReadOnlyList<Customer360Event>> ListEventsForUserAsync(Guid userId, int take, CancellationToken cancellationToken);
}
