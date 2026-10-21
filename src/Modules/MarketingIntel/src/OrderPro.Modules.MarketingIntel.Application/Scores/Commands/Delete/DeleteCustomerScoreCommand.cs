using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Commands.Delete;

public sealed record DeleteCustomerScoreCommand(Guid Id) : ICommand;
