using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantIncoming;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Assistant.Queries;

internal interface IAssistantQueryRepository : IQueryRepository
{
    Task<List<AssistantIncomingItemResponse>> GetAssistantIncomingAsync(Guid? productId, CancellationToken cancellationToken);
    Task<AssistantAvailabilityResponse> GetAssistantProductAvailabilityAsync(Guid? productId, CancellationToken cancellationToken);
}
