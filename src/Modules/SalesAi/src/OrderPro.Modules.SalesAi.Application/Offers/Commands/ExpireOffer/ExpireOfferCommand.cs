using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ExpireOffer;

public sealed record ExpireOfferCommand(Guid Id) : ICommand;
