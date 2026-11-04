using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Commands.TrackCustomerEvents;

public sealed record TrackCustomerEventCommand(
    string Name,
    Guid? CustomerId,
    Guid? UserId,
    string? PayloadJson,
    string? EventKey = null,
    Guid? StoreId = null,
    string? SessionKey = null,
    EventSource Source = EventSource.Server) : ICommand<Guid>;
