namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

public sealed record AssistantAvailabilityResponse(
    Guid ProductId,
    decimal OnHand,
    decimal Reserved,
    decimal Quarantined,
    decimal Available,
    int WarehouseCount);
