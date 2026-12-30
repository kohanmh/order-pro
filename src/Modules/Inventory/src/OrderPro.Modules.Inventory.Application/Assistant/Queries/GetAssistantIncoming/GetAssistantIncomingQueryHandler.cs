using OrderPro.Modules.Inventory.Application.Assistant.Queries;
namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantIncoming;

internal sealed class GetAssistantIncomingQueryHandler(
    IAssistantQueryRepository repository,
    IDateTimeProvider clock)
    : IQueryHandler<GetAssistantIncomingQuery, AssistantIncomingResponse>
{
    public async Task<Result<AssistantIncomingResponse>> Handle(
        GetAssistantIncomingQuery request,
        CancellationToken cancellationToken)
    {

        List<AssistantIncomingItemResponse> items =
            await repository.GetAssistantIncomingAsync(request.ProductId, cancellationToken);

        return new AssistantIncomingResponse(items, clock.UtcNow);
    }
}
