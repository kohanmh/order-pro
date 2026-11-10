using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal sealed class GetAssistantMemories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("assistant/memory", async (
            Guid customerId,
            Guid storeId,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AssistantChatMemory>> result = await sender.Send(
                new ListCustomerMemoriesQuery(customerId, storeId, AssistantHttp.Bearer(httpContext)),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerAssistantWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
