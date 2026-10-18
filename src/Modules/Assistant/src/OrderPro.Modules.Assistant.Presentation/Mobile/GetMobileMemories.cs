using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class GetMobileMemories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/assistant/memories", async (
            Guid customerId,
            Guid storeId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AssistantChatMemory>> result = await sender.Send(
                new ListCustomerMemoriesQuery(customerId, storeId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
