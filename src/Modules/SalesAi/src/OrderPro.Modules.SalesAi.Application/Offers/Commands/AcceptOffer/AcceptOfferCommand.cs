using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.AcceptOffer;

public sealed record AcceptOfferCommand(Guid Id) : ICommand;
