

namespace OrderPro.Modules.Ordering.Application.Returns;

public sealed record ReturnReceiptResponse(
    Guid Id,
    string ReceiptNumber,
    Guid ReturnRequestId,
    Guid WarehouseId,
    Guid ReceivedBy,
    DateTime ReceivedAtUtc,
    bool Replayed,
    IReadOnlyList<ReturnReceiptLineResponse> Lines);
