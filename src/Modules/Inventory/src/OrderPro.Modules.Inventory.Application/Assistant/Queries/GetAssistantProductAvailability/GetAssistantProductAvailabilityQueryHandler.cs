using OrderPro.Modules.Inventory.Application.Assistant.Queries;
namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

internal sealed class GetAssistantProductAvailabilityQueryHandler(IAssistantQueryRepository repository)
    : IQueryHandler<GetAssistantProductAvailabilityQuery, AssistantAvailabilityResponse>
{
    public async Task<Result<AssistantAvailabilityResponse>> Handle(
        GetAssistantProductAvailabilityQuery request,
        CancellationToken cancellationToken)
    {

        AssistantAvailabilityResponse row = await repository.GetAssistantProductAvailabilityAsync(request.ProductId, cancellationToken);

        return row;
    }
}
