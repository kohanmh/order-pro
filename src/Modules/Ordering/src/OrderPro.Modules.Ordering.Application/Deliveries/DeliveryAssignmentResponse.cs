

namespace OrderPro.Modules.Ordering.Application.Deliveries;

public sealed record DeliveryAssignmentResponse(
    Guid Id,
    Guid OrderId,
    string Status,
    string? ProofObjectKey,
    string? FailureReason)
{
    public IReadOnlyList<DeliveryGiftItemResponse> GiftItems { get; init; } = [];
}

public sealed record DeliveryGiftItemResponse(
    Guid OrderLineId, Guid ProductId, string Name, int Quantity, string Unit, string GiftReference);
