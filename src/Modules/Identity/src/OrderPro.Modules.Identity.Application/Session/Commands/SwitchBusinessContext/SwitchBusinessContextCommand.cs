using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Session.Commands.SwitchBusinessContext;

public sealed record SwitchBusinessContextCommand(
    Guid UserId,
    string? ExternalSessionId,
    Guid CustomerId,
    Guid StoreId) : ICommand;
