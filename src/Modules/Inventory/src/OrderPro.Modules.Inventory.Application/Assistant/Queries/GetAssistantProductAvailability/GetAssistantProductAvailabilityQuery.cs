namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

public sealed record GetAssistantProductAvailabilityQuery(Guid ProductId)
    : IQuery<AssistantAvailabilityResponse>;
