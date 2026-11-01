using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.RejectCustomerOffer;

public sealed record RejectCustomerOfferCommand(
    Guid Id,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId) : ICommand;
