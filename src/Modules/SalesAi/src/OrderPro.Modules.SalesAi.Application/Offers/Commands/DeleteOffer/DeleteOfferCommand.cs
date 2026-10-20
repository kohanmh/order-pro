using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.DeleteOffer;

public sealed record DeleteOfferCommand(Guid Id) : ICommand;
