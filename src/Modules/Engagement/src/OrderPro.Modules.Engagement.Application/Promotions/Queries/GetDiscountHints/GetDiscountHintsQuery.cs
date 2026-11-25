using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetDiscountHints;

public sealed record GetDiscountHintsQuery(long SubtotalMinorUnits, int Quantity)
    : IQuery<IReadOnlyList<DiscountHintResponse>>;

public sealed record DiscountHintResponse(
    Guid DiscountId,
    string Name,
    string Message,
    long MissingAmountMinorUnits,
    int MissingQuantity);
