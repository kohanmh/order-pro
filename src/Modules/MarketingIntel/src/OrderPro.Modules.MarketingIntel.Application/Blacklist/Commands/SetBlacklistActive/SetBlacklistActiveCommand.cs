using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.SetBlacklistActive;

public sealed record SetBlacklistActiveCommand(Guid Id, bool IsActive) : ICommand;
