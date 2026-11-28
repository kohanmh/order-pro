

namespace OrderPro.Modules.Ordering.Application.Returns;

public sealed record ReturnReceiptLineResponse(
    Guid Id,
    Guid ReturnItemId,
    int Quantity,
    string InspectedCondition,
    Guid OriginalLotId,
    Guid ReceivedLotId,
    string Notes);
