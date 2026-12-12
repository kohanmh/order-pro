namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;

public sealed record InventoryOperationItemResponse(
    Guid Id,
    string Operation,
    string IdempotencyKey,
    Guid ResourceId,
    DateTime CreatedAtUtc);
