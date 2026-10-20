using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Delete;

public sealed record DeleteBlacklistCommand(Guid Id) : ICommand;
