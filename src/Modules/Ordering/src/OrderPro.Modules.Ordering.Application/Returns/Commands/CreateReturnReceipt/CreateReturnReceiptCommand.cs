using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.CreateReturnReceipt;

public sealed record CreateReturnReceiptLine(
    Guid ReturnItemId,
    int Quantity,
    string InspectedCondition,
    Guid OriginalLotId,
    Guid ReceivedLotId,
    string Notes);

public sealed record CreateReturnReceiptCommand(
    Guid ActorId,
    Guid ReturnId,
    string ReceiptNumber,
    Guid WarehouseId,
    IReadOnlyList<CreateReturnReceiptLine> Lines,
    string IdempotencyKey) : ICommand<ReturnReceiptResponse>;
