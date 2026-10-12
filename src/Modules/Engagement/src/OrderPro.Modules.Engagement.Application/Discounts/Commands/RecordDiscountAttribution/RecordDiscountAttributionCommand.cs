using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.RecordDiscountAttribution;

public sealed record DiscountAllocationLineInput(Guid OrderItemId, decimal Amount);

public sealed record RecordDiscountAttributionCommand(
    Guid DiscountUsageId,
    IReadOnlyList<DiscountAllocationLineInput> Lines,
    string IdempotencyKey,
    string AccessToken = "") : ICommand<DiscountAttributionResponse>;

public sealed record DiscountAttributionResponse(
    Guid DiscountUsageId,
    decimal UsageAmount,
    decimal AllocatedAmount,
    int LineCount,
    bool Replayed);
