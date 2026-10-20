using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Transition;

public sealed record TransitionModelCommand(Guid Id, string Status) : ICommand;
