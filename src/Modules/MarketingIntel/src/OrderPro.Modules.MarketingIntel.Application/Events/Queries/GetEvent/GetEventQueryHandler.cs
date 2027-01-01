using OrderPro.Modules.MarketingIntel.Application.Events.Queries;
using OrderPro.Modules.MarketingIntel.Application.Events.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.GetEvent;

internal sealed class GetEventQueryHandler(
    IEventsQueryRepository queries,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetEventQuery, EventResponse>
{
    public async Task<Result<EventResponse>> Handle(GetEventQuery request, CancellationToken cancellationToken)
    {
        GetEventRow? row = await queries.GetEventAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<EventResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            row.UserId is Guid userId && userId != Guid.Empty ? [userId] : [],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await ListEventsQueryHandler.LoadCustomerNamesAsync(
            host,
            row.CustomerId is Guid customerId && customerId != Guid.Empty ? [customerId] : [],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> storeNames = await ListEventsQueryHandler.LoadStoreNamesAsync(
            host,
            row.StoreId is Guid storeId && storeId != Guid.Empty ? [storeId] : [],
            cancellationToken);

        return new EventResponse(
            row.Id,
            CustomerEventLabels.TypeToPersian(row.Name),
            ListEventsQueryHandler.NamedOrNull(row.UserId, userNames),
            ListEventsQueryHandler.NamedOrNull(row.CustomerId, customerNames),
            ListEventsQueryHandler.NamedOrNull(row.StoreId, storeNames),
            CustomerEventLabels.SourceToPersian(row.Source),
            row.IdempotencyScope,
            row.SessionKey,
            row.PayloadJson,
            row.EventKey,
            row.OccurredAtUtc,
            row.CreatedAtUtc);
    }
}
