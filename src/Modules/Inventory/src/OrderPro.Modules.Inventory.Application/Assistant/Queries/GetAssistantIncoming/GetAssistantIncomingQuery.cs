namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantIncoming;

public sealed record GetAssistantIncomingQuery(Guid? ProductId) : IQuery<AssistantIncomingResponse>;
