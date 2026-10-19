using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.RejectOffer;

public sealed record RejectOfferCommand(Guid Id) : ICommand;
