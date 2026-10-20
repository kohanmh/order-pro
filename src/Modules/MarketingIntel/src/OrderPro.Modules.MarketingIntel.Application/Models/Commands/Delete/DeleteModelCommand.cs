using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Delete;

public sealed record DeleteModelCommand(Guid Id) : ICommand;
