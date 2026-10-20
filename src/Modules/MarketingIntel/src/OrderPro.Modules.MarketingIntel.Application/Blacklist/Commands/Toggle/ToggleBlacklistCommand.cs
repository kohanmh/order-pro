using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Toggle;

public sealed record ToggleBlacklistCommand(Guid Id) : ICommand;
