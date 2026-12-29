using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.UpdateOffer;

public sealed record UpdateOfferCommand(
    Guid Id,
    Guid CustomerId,
    Guid? ProductId,
    decimal Amount,
    Guid? PolicyId = null,
    Guid? StoreId = null,
    Guid? OpportunityId = null,
    Guid? UserId = null,
    decimal? ListPriceMinorUnits = null,
    decimal? DiscountPercent = null,
    int SuggestedQuantity = 1,
    string? OfferKind = null,
    string? Status = null,
    string? ApprovalStatus = null,
    string? Pitch = null,
    string? Reason = null,
    string? TermsJson = null,
    DateTime? ExpiresAtUtc = null,
    bool VisitorSession = false) : ICommand;
