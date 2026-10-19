using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ApproveOffer;

public sealed record ApproveOfferCommand(Guid Id) : ICommand;
