using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Delete;

public sealed record DeleteConsentCommand(Guid Id) : ICommand;
