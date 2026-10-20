using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Webhooks;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Commands;

public sealed record TrackCustomerEventCommand(
    string Name,
    Guid? CustomerId,
    Guid? UserId,
    string? PayloadJson,
    string? EventKey = null,
    Guid? StoreId = null,
    string? SessionKey = null,
    EventSource Source = EventSource.Server) : ICommand<Guid>;

internal sealed class TrackCustomerEventCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOutboundWebhookDispatcher webhooks)
    : ICommandHandler<TrackCustomerEventCommand, Guid>
{
    public async Task<Result<Guid>> Handle(TrackCustomerEventCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        string? eventKey = string.IsNullOrWhiteSpace(request.EventKey) ? null : request.EventKey.Trim();
        if (eventKey is not null)
        {
            CustomerEvent? existing = await store.FindEventByKeyAsync(eventKey, cancellationToken);
            if (existing is not null)
            {
                return existing.Id;
            }
        }

        var tracked = CustomerEvent.Track(
            request.Name,
            request.CustomerId,
            request.UserId,
            request.PayloadJson,
            clock.UtcNow,
            eventKey,
            request.StoreId,
            request.SessionKey,
            request.Source);
        store.AddEvent(tracked);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await webhooks.DispatchAsync(
            tracked.Name,
            $$"""{"id":"{{tracked.Id:D}}","name":"{{tracked.Name}}"}""",
            cancellationToken);
        return tracked.Id;
    }
}
