using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Create;

public sealed record CreateBlacklistCommand(Guid? UserId, string? Destination, string? Reason) : ICommand<Guid>;
