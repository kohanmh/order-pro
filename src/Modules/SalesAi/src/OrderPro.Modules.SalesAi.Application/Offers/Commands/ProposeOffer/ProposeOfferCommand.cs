using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;

public sealed record ProposeOfferCommand(
    Guid CustomerId,
    Guid ProductId,
    decimal Amount,
    Guid? PolicyId = null,
    Guid? StoreId = null,
    Guid? OpportunityId = null,
    decimal? ListPriceMinorUnits = null,
    decimal? DiscountPercent = null,
    int SuggestedQuantity = 1) : ICommand<Guid>;
