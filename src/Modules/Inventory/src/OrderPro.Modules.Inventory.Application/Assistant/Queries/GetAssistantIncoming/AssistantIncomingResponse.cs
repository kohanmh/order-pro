namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantIncoming;

public sealed record AssistantIncomingItemResponse(
    Guid Id,
    string ReceiptNumber,
    Guid WarehouseId,
    Guid ProductId,
    decimal Quantity,
    string LotNumber,
    DateTime ExpectedAtUtc);

public sealed record AssistantIncomingResponse(
    IReadOnlyList<AssistantIncomingItemResponse> Items,
    DateTime AsOfUtc);
